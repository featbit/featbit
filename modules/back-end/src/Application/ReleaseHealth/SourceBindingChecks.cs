using Application.Bases;
using Application.Bases.Exceptions;
using Application.Services.ReleaseHealth;
using Domain.ReleaseHealth;

namespace Application.ReleaseHealth;

/// <summary>
/// Reads and checks what a source binding refers to, and previews its query. Shared by the binding requests.
/// </summary>
public class SourceBindingChecks(
    IMetricService metricService,
    IEnvironmentService envService,
    IMetricSourceService metricSourceService,
    ICredentialProtector protector,
    IEnumerable<IQueryPreviewer> previewers)
{
    /// <summary>
    /// Returns the metric's current version, after checking the metric belongs to the environment's project.
    /// </summary>
    public async Task<MetricVersion> GetCurrentVersionAsync(Guid envId, Guid metricId)
    {
        var metric = await metricService.GetAsync(metricId);
        var env = await envService.GetAsync(envId);
        if (env.ProjectId != metric.ProjectId)
        {
            throw new EntityNotFoundException(nameof(Metric), metricId.ToString());
        }

        var versions = await metricService.GetCurrentVersionsAsync([metricId]);
        return versions.Single();
    }

    /// <summary>
    /// Returns the metric version and the metric source of a binding, after checking the version is still the
    /// metric's current one, the metric source belongs to the environment and the query fits its provider.
    /// </summary>
    public async Task<(MetricVersion Version, MetricSource Source)> GetTargetsAsync(
        Guid envId,
        Guid metricId,
        SourceBindingPayload payload)
    {
        // the version the client saw may have been replaced since
        var version = await GetCurrentVersionAsync(envId, metricId);
        if (version.Id != payload.MetricVersionId)
        {
            throw new ConflictException(nameof(MetricVersion), payload.MetricVersionId);
        }

        var metricSource = await metricSourceService.GetAsync(payload.MetricSourceId);
        if (metricSource.EnvId != envId)
        {
            throw new EntityNotFoundException(nameof(MetricSource), payload.MetricSourceId.ToString());
        }

        if (!payload.Query.IsValid(metricSource.ProviderType))
        {
            throw new BusinessException(ErrorCodes.ProviderNotSupported);
        }

        return (version, metricSource);
    }

    /// <summary>
    /// Runs the query on the metric source and checks every value against the version's result contract.
    /// </summary>
    public async Task<QueryPreview> PreviewAsync(
        MetricVersion version,
        MetricSource metricSource,
        SourceQuery query,
        CancellationToken cancellationToken)
    {
        var credential = metricSource.Credential == null
            ? null
            : protector.Unprotect(metricSource.EnvId, metricSource.Credential);

        var previewer = previewers.Single(x => x.ProviderType == metricSource.ProviderType);
        var preview = await previewer.PreviewAsync(metricSource.Settings, credential, query, cancellationToken);

        if (preview.Success && !preview.Points.All(point => version.ResultContract.Accepts(point.Value)))
        {
            preview.Fail(QueryPreviewReasons.ValueOutOfRange);
        }

        return preview;
    }
}
