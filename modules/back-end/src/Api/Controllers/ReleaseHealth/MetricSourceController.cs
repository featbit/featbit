using Api.Authentication;
using Application.ReleaseHealth;
using Domain.Policies;

namespace Api.Controllers.ReleaseHealth;

[Authorize(Permissions.CanAccessEnv)]
[Route("api/v{version:apiVersion}/envs/{envId:guid}/release-health/metric-sources")]
public class MetricSourceController : ApiControllerBase
{
    /// <summary>
    /// Get metric source list of an environment
    /// </summary>
    /// <remarks>
    /// Get the metric sources of an environment, ordered by name. A metric source is a connection to a Prometheus-
    /// compatible service or to Azure Monitor. Passwords, tokens and client secrets are never returned.
    /// </remarks>
    [OpenApi]
    [HttpGet]
    public async Task<ApiResponse<IEnumerable<MetricSourceVm>>> GetListAsync(Guid envId)
    {
        var request = new GetMetricSources
        {
            EnvId = envId
        };

        var metricSources = await Mediator.Send(request);
        return Ok(metricSources);
    }

    /// <summary>
    /// Get a metric source
    /// </summary>
    /// <remarks>
    /// Get a single metric source by ID. Passwords, tokens and client secrets are never returned.
    /// </remarks>
    [OpenApi]
    [HttpGet("{id:guid}")]
    public async Task<ApiResponse<MetricSourceVm>> GetAsync(Guid envId, Guid id)
    {
        var request = new GetMetricSource
        {
            EnvId = envId,
            Id = id
        };

        var metricSource = await Mediator.Send(request);
        return Ok(metricSource);
    }

    /// <summary>
    /// Create a metric source
    /// </summary>
    /// <remarks>
    /// Create a connection to a Prometheus-compatible service or to Azure Monitor. The credential is encrypted before
    /// it is stored, and it is never returned.
    /// </remarks>
    [OpenApi]
    [HttpPost]
    [Authorize(Permissions.ManageReleaseMetricSources)]
    public async Task<ApiResponse<MetricSourceVm>> CreateAsync(
        Guid envId,
        MetricSourcePayload payload)
    {
        var request = new CreateMetricSource(WorkspaceId, OrgId, envId, payload);

        var metricSource = await Mediator.Send(request);
        return Ok(metricSource);
    }

    /// <summary>
    /// Update a metric source
    /// </summary>
    /// <remarks>
    /// Update a metric source. Leave out the credential to keep the stored one. The stored credential is cleared if
    /// the provider type or the Prometheus endpoint changes.
    /// </remarks>
    [OpenApi]
    [HttpPut("{id:guid}")]
    [Authorize(Permissions.ManageReleaseMetricSources)]
    public async Task<ApiResponse<MetricSourceVm>> UpdateAsync(Guid envId, Guid id, MetricSourcePayload payload)
    {
        var request = new UpdateMetricSource(WorkspaceId, OrgId, envId, id, payload);

        var metricSource = await Mediator.Send(request);
        return Ok(metricSource);
    }

    /// <summary>
    /// Test a metric source
    /// </summary>
    /// <remarks>
    /// Connect to the provider with the saved settings and credential. A failed connection also returns status 200,
    /// with the reason in the result.
    /// </remarks>
    [OpenApi]
    [HttpPost("{id:guid}/test")]
    [Authorize(Permissions.ManageReleaseMetricSources)]
    public async Task<ApiResponse<ConnectionTestResult>> TestAsync(Guid envId, Guid id)
    {
        var request = new TestMetricSource
        {
            EnvId = envId,
            Id = id
        };

        var result = await Mediator.Send(request);
        return Ok(result);
    }

    /// <summary>
    /// Delete a metric source
    /// </summary>
    /// <remarks>
    /// Permanently delete a metric source. Metrics that use it are no longer collected in this environment. This
    /// action cannot be undone.
    /// </remarks>
    [OpenApi]
    [HttpDelete("{id:guid}")]
    [Authorize(Permissions.ManageReleaseMetricSources)]
    public async Task<ApiResponse<bool>> DeleteAsync(Guid envId, Guid id)
    {
        var request = new DeleteMetricSource
        {
            WorkspaceId = WorkspaceId,
            OrgId = OrgId,
            EnvId = envId,
            Id = id
        };

        var success = await Mediator.Send(request);
        return Ok(success);
    }
}
