using Application.Bases.Models;
using Application.ReleaseHealth;
using Domain.Policies;

namespace Api.Controllers.ReleaseHealth;

[Authorize(Permissions.CanAccessProject)]
[Route("api/v{version:apiVersion}/projects/{projectId:guid}/release-health/metrics")]
public class MetricController : ApiControllerBase
{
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

    [HttpPost]
    [Authorize(Permissions.ManageReleaseMetrics)]
    public async Task<ApiResponse<MetricVm>> CreateAsync(Guid projectId, CreateMetricPayload payload)
    {
        var request = new CreateMetric(projectId, payload);

        var metric = await Mediator.Send(request);
        return Ok(metric);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Permissions.ManageReleaseMetrics)]
    public async Task<ApiResponse<MetricVm>> UpdateAsync(Guid projectId, Guid id, MetricPayload payload)
    {
        var request = new UpdateMetric(projectId, id, payload);

        var metric = await Mediator.Send(request);
        return Ok(metric);
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Permissions.ManageReleaseMetrics)]
    public async Task<ApiResponse<bool>> DeleteAsync(Guid projectId, Guid id)
    {
        var request = new DeleteMetric
        {
            ProjectId = projectId,
            Id = id
        };

        var success = await Mediator.Send(request);
        return Ok(success);
    }
}
