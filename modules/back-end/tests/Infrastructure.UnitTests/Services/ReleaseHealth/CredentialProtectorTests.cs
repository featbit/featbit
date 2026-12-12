using System.Security.Cryptography;
using Application.Bases;
using Application.Bases.Exceptions;
using Domain.ReleaseHealth;
using Infrastructure.Services.ReleaseHealth;
using Microsoft.Extensions.Configuration;

namespace Infrastructure.UnitTests.Services.ReleaseHealth;

public class CredentialProtectorTests
{
    private static readonly Guid EnvId = Guid.NewGuid();

    private static readonly MetricSourceCredential Credential = new()
    {
        Prometheus = new PrometheusCredential { Token = "token-1" }
    };

    private static CredentialProtector NewProtector(string? key) => new(
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { [CredentialProtector.KeyName] = key })
            .Build()
    );

    private static string NewKey() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

    [Fact]
    public void Protect_ThenUnprotect_ReturnsCredential()
    {
        var protector = NewProtector(NewKey());

        var credential = protector.Unprotect(EnvId, protector.Protect(EnvId, Credential));

        Assert.Equal("token-1", credential.Prometheus.Token);
    }

    [Fact]
    public void Unprotect_InAnotherEnvironment_Fails()
    {
        var protector = NewProtector(NewKey());
        var protectedCredential = protector.Protect(EnvId, Credential);

        var ex = Assert.Throws<BusinessException>(() => protector.Unprotect(Guid.NewGuid(), protectedCredential));

        Assert.Equal(ErrorCodes.CredentialCannotBeDecrypted, ex.Message);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("not-a-256-bit-key")]
    public void Protect_WithoutValidKey_Fails(string? key)
    {
        var ex = Assert.Throws<BusinessException>(() => NewProtector(key).Protect(EnvId, Credential));

        Assert.Equal(ErrorCodes.CredentialKeyMissingOrInvalid, ex.Message);
    }
}
