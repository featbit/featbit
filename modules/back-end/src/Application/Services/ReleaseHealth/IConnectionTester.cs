using Application.ReleaseHealth;
using Domain.ReleaseHealth;

namespace Application.Services.ReleaseHealth;

/// <summary>
/// Sends read-only queries to one type of provider: a small one to check it can be reached and queried, and a
/// binding's query to preview or collect its result.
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

    /// <summary>
    /// Runs the query over a time range and reads the points of its single series. It doesn't check the values against
    /// a result contract.
    /// </summary>
    /// <param name="settings">The settings of the metric source.</param>
    /// <param name="credential">The decrypted credential, or null when the metric source has none.</param>
    /// <param name="query">The query, for the same provider as the metric source.</param>
    /// <param name="start">The start of the time range, in UTC.</param>
    /// <param name="end">The end of the time range, in UTC.</param>
    /// <param name="cancellationToken">Cancels the query.</param>
    Task<PreviewResult> PreviewAsync(
        MetricSourceSettings settings,
        MetricSourceCredential credential,
        QueryConfiguration query,
        DateTime start,
        DateTime end,
        CancellationToken cancellationToken);
}
