using Api.Authentication;
using Application.Bases.Models;
using Application.ReleaseHealth;
using Domain.Policies;

namespace Api.Controllers.ReleaseHealth;

[Authorize(Permissions.CanAccessEnv)]
[Route("api/v{version:apiVersion}/envs/{envId:guid}/release-health/metrics/{metricId:guid}/source-binding")]
public class MetricSourceBindingController : ApiControllerBase
{
    /// <summary>
    /// Save the source binding of a release metric
    /// </summary>
    /// <remarks>
    /// Set which metric source and query a metric uses in an environment. After the first binding is saved, the
    /// metric is paused until its monitor is resumed. A later change creates a new revision.
    /// </remarks>
    [OpenApi]
    [HttpPut]
    [Authorize(Permissions.ManageReleaseMetricSources)]
    public async Task<ApiResponse<SourceBindingVm>> UpsertAsync(
        Guid envId, Guid metricId, SourceBindingPayload payload)
    {
        var request = new UpsertSourceBinding(WorkspaceId, OrgId, envId, metricId, payload);
        var binding = await Mediator.Send(request);

        return Ok(binding);
    }

    /// <summary>
    /// Get the source binding of a release metric
    /// </summary>
    /// <remarks>
    /// Get the metric source and query that the current version of a metric uses in an environment, or null if there
    /// is none yet.
    /// </remarks>
    [OpenApi]
    [HttpGet]
    public async Task<ApiResponse<SourceBindingVm>> GetAsync(Guid envId, Guid metricId)
    {
        var request = new GetSourceBinding { EnvId = envId, MetricId = metricId };
        var binding = await Mediator.Send(request);

        return Ok(binding);
    }

    /// <summary>
    /// Preview a source binding
    /// </summary>
    /// <remarks>
    /// Run a query over the last hour and check its points against the current version of the metric. Nothing is
    /// saved. A failed query also returns status 200, with the reason in the result.
    /// </remarks>
    [OpenApi]
    [HttpPost("preview")]
    [Authorize(Permissions.ManageReleaseMetricSources)]
    public async Task<ApiResponse<PreviewResult>> PreviewAsync(
        Guid envId, Guid metricId, SourceBindingPayload payload)
    {
        var request = new PreviewSourceBinding(envId, metricId, payload);
        var result = await Mediator.Send(request);

        return Ok(result);
    }

    /// <summary>
    /// Get the source binding history of a release metric
    /// </summary>
    /// <remarks>
    /// Get every source binding that was saved for a metric in an environment, newest first.
    /// </remarks>
    [OpenApi]
    [HttpGet("history")]
    public async Task<ApiResponse<PagedResult<SourceBindingVm>>> GetHistoryAsync(
        Guid envId, Guid metricId, [FromQuery] MetricFilter filter)
    {
        var request = new GetBindingHistory
        {
            EnvId = envId,
            MetricId = metricId,
            Filter = filter
        };
        var history = await Mediator.Send(request);

        return Ok(history);
    }
}
