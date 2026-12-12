using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Application.Bases;
using Application.Bases.Exceptions;
using Application.Services.ReleaseHealth;
using Domain.ReleaseHealth;
using Microsoft.Extensions.Configuration;

namespace Infrastructure.Services.ReleaseHealth;

/// <summary>
/// Encrypts with AES-256-GCM. The result is "v1." followed by base64(nonce + tag + ciphertext).
/// The key is only read when a credential is encrypted or decrypted, so a deployment that doesn't use
/// release health starts and runs without one.
/// </summary>
public class CredentialProtector(IConfiguration configuration) : ICredentialProtector
{
    public const string KeyName = "ReleaseHealth:CredentialKey";

    private const string Version = "v1.";
    private const int KeySize = 32;
    private const int NonceSize = 12;
    private const int TagSize = 16;

    public string Protect(Guid envId, MetricSourceCredential credential)
    {
        using var aes = new AesGcm(GetKey(), TagSize);

        var plaintext = JsonSerializer.SerializeToUtf8Bytes(credential, JsonSerializerOptions.Web);
        var data = new byte[NonceSize + TagSize + plaintext.Length];
        var nonce = data.AsSpan(0, NonceSize);
        var tag = data.AsSpan(NonceSize, TagSize);
        var ciphertext = data.AsSpan(NonceSize + TagSize);

        RandomNumberGenerator.Fill(nonce);
        aes.Encrypt(nonce, plaintext, ciphertext, tag, GetAssociatedData(envId));

        return Version + Convert.ToBase64String(data);
    }

    public MetricSourceCredential Unprotect(Guid envId, string protectedCredential)
    {
        using var aes = new AesGcm(GetKey(), TagSize);

        try
        {
            if (!protectedCredential.StartsWith(Version, StringComparison.Ordinal))
            {
                throw new FormatException();
            }

            var data = Convert.FromBase64String(protectedCredential[Version.Length..]);
            if (data.Length < NonceSize + TagSize)
            {
                throw new FormatException();
            }

            var nonce = data.AsSpan(0, NonceSize);
            var tag = data.AsSpan(NonceSize, TagSize);
            var ciphertext = data.AsSpan(NonceSize + TagSize);
            var plaintext = new byte[ciphertext.Length];
            aes.Decrypt(nonce, ciphertext, tag, plaintext, GetAssociatedData(envId));

            return JsonSerializer.Deserialize<MetricSourceCredential>(plaintext, JsonSerializerOptions.Web)!;
        }
        catch (Exception ex) when (ex is FormatException or CryptographicException)
        {
            throw new BusinessException(ErrorCodes.CredentialCannotBeDecrypted);
        }
    }

    private byte[] GetKey()
    {
        var key = new byte[KeySize];
        var value = configuration[KeyName] ?? string.Empty;
        if (!Convert.TryFromBase64String(value, key, out var size) || size != KeySize)
        {
            throw new BusinessException(ErrorCodes.CredentialKeyMissingOrInvalid);
        }

        return key;
    }

    // authenticated but not stored: decryption fails if the credential was copied to another environment
    private static byte[] GetAssociatedData(Guid envId) =>
        Encoding.UTF8.GetBytes($"FeatBit.ReleaseHealth.MetricSourceCredential:{envId}");
}
