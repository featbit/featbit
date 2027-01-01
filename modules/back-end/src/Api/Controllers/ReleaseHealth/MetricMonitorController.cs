using Api.Authentication;
using Application.ReleaseHealth;
using Domain.Policies;

namespace Api.Controllers.ReleaseHealth;

[Authorize(Permissions.CanAccessEnv)]
[Route("api/v{version:apiVersion}/envs/{envId:guid}/release-health/metrics/{metricId:guid}/monitor")]
public class MetricMonitorController : ApiControllerBase
{
    /// <summary>
    /// Get the monitor of a release metric
    /// </summary>
    /// <remarks>
    /// Get whether a metric is paused in an environment, how many flags use it there, and the source binding in use.
    /// </remarks>
    [OpenApi]
    [HttpGet]
    public async Task<ApiResponse<MetricMonitorVm>> GetAsync(Guid envId, Guid metricId)
    {
        var request = new GetMetricMonitor { EnvId = envId, MetricId = metricId };
        var monitor = await Mediator.Send(request);

        return Ok(monitor);
    }

    /// <summary>
    /// Get the collected points of a release metric
    /// </summary>
    /// <remarks>
    /// Get the points that were collected in a time range, in one group for each source binding. Points are kept for
    /// 7 days.
    /// </remarks>
    [OpenApi]
    [HttpGet("points")]
    public async Task<ApiResponse<ICollection<BindingPointsVm>>> GetPointsAsync(
        Guid envId, Guid metricId, [FromQuery] MetricPointFilter filter)
    {
        var request = new GetMetricPoints
        {
            EnvId = envId,
            MetricId = metricId,
            Filter = filter
        };
        var points = await Mediator.Send(request);

        return Ok(points);
    }

    /// <summary>
    /// Pause a release metric
    /// </summary>
    /// <remarks>
    /// Stop collecting a metric in an environment and checking its alert rules, for every flag that uses it there.
    /// </remarks>
    [OpenApi]
    [HttpPut("pause")]
    [Authorize(Permissions.ManageReleaseMetricMonitors)]
    public async Task<ApiResponse<bool>> PauseAsync(Guid envId, Guid metricId)
    {
        var request = new PauseMetric { WorkspaceId = WorkspaceId, OrgId = OrgId, EnvId = envId, MetricId = metricId };
        var success = await Mediator.Send(request);

        return Ok(success);
    }

    /// <summary>
    /// Resume a release metric
    /// </summary>
    /// <remarks>
    /// Start collecting a metric in an environment, for the first time or after a pause. The metric is only collected
    /// while a flag uses it there.
    /// </remarks>
    [OpenApi]
    [HttpPut("resume")]
    [Authorize(Permissions.ManageReleaseMetricMonitors)]
    public async Task<ApiResponse<bool>> ResumeAsync(Guid envId, Guid metricId)
    {
        var request = new ResumeMetric { WorkspaceId = WorkspaceId, OrgId = OrgId, EnvId = envId, MetricId = metricId };
        var success = await Mediator.Send(request);

        return Ok(success);
    }
}
