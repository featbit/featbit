using Domain.ReleaseHealth;

namespace Application.Services.ReleaseHealth;

/// <summary>
/// Encrypts and decrypts metric source credentials. An encrypted credential can only be decrypted for the
/// environment it was encrypted for.
/// </summary>
public interface ICredentialProtector
{
    string Protect(Guid envId, MetricSourceCredential credential);

    MetricSourceCredential Unprotect(Guid envId, string protectedCredential);
}
