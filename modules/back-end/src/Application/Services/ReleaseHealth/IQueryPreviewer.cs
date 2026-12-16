using Application.ReleaseHealth;
using Domain.ReleaseHealth;

namespace Application.Services.ReleaseHealth;

/// <summary>
/// Runs a source binding's query once on one type of provider, over the last hour.
/// </summary>
public interface IQueryPreviewer
{
    string ProviderType { get; }

    /// <summary>
    /// Runs the query and returns its points. It doesn't check them against a result contract, apart from needing
    /// at most one series of finite numbers in time order.
    /// </summary>
    /// <param name="settings">The settings of the metric source.</param>
    /// <param name="credential">The decrypted credential, or null when the metric source has none.</param>
    /// <param name="query">The query to run.</param>
    /// <param name="cancellationToken">Cancels the preview.</param>
    Task<QueryPreview> PreviewAsync(
        MetricSourceSettings settings,
        MetricSourceCredential credential,
        SourceQuery query,
        CancellationToken cancellationToken);
}
