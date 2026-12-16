using Application.ReleaseHealth;
using Domain.ReleaseHealth;

namespace Application.Services.ReleaseHealth;

/// <summary>
/// Checks that one type of provider can be reached and queried, with one small read-only request.
/// </summary>
public interface IConnectionTester
{
    string ProviderType { get; }

    /// <param name="settings">The settings of the metric source.</param>
    /// <param name="credential">The decrypted credential, or null when the metric source has none.</param>
    /// <param name="cancellationToken">Cancels the test.</param>
    Task<ConnectionTestResult> TestAsync(
        MetricSourceSettings settings,
        MetricSourceCredential credential,
        CancellationToken cancellationToken);
}
