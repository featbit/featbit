using Api.Authentication;
using Application.Bases.Models;
using Application.ReleaseHealth;
using Domain.Policies;

namespace Api.Controllers.ReleaseHealth;

[Authorize(Permissions.CanAccessProject)]
[Route("api/v{version:apiVersion}/projects/{projectId:guid}/release-health/metrics")]
public class MetricController : ApiControllerBase
{
    /// <summary>
    /// Get release metric list of a project
    /// </summary>
    /// <remarks>
    /// Get the release metrics of a project, newest first. Each metric shows only its current version.
    /// </remarks>
    [OpenApi]
    [HttpGet]
    public async Task<ApiResponse<PagedResult<MetricVm>>> GetListAsync(Guid projectId, [FromQuery] MetricFilter filter)
    {
        var request = new GetMetrics
        {
            ProjectId = projectId,
            Filter = filter
        };

        var metrics = await Mediator.Send(request);
        return Ok(metrics);
    }

    /// <summary>
    /// Get a release metric
    /// </summary>
    /// <remarks>
    /// Get a single release metric by ID, with all its versions.
    /// </remarks>
    [OpenApi]
    [HttpGet("{id:guid}")]
    public async Task<ApiResponse<MetricVm>> GetAsync(Guid projectId, Guid id)
    {
        var request = new GetMetric
        {
            ProjectId = projectId,
            Id = id
        };

        var metric = await Mediator.Send(request);
        return Ok(metric);
    }

    /// <summary>
    /// Create a release metric
    /// </summary>
    /// <remarks>
    /// Create a release metric. All environments of the project share it. To collect it in an environment, save a
    /// source binding there, resume its monitor and add the metric to a flag.
    /// </remarks>
    [OpenApi]
    [HttpPost]
    [Authorize(Permissions.ManageReleaseMetrics)]
    public async Task<ApiResponse<MetricVm>> CreateAsync(Guid projectId, CreateMetricPayload payload)
    {
        var request = new CreateMetric(WorkspaceId, OrgId, projectId, payload);

        var metric = await Mediator.Send(request);
        return Ok(metric);
    }

    /// <summary>
    /// Update a release metric
    /// </summary>
    /// <remarks>
    /// Update a release metric. A change to its result semantics or result contract creates a new version. Each
    /// environment keeps using its old version until a source binding is saved for the new one.
    /// </remarks>
    [OpenApi]
    [HttpPut("{id:guid}")]
    [Authorize(Permissions.ManageReleaseMetrics)]
    public async Task<ApiResponse<MetricVm>> UpdateAsync(Guid projectId, Guid id, MetricPayload payload)
    {
        var request = new UpdateMetric(WorkspaceId, OrgId, projectId, id, payload);

        var metric = await Mediator.Send(request);
        return Ok(metric);
    }

    /// <summary>
    /// Delete a release metric
    /// </summary>
    /// <remarks>
    /// Permanently delete a release metric. It is no longer collected in any environment, and its alert rules are no
    /// longer checked. This action cannot be undone.
    /// </remarks>
    [OpenApi]
    [HttpDelete("{id:guid}")]
    [Authorize(Permissions.ManageReleaseMetrics)]
    public async Task<ApiResponse<bool>> DeleteAsync(Guid projectId, Guid id)
    {
        var request = new DeleteMetric
        {
            WorkspaceId = WorkspaceId,
            OrgId = OrgId,
            ProjectId = projectId,
            Id = id
        };

        var success = await Mediator.Send(request);
        return Ok(success);
    }
}
