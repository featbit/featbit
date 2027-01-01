using Application.ReleaseHealth;
using Domain.Policies;

namespace Api.Controllers.ReleaseHealth;

[Authorize(Permissions.CanAccessEnv)]
[Route("api/v{version:apiVersion}/envs/{envId:guid}/release-health/metric-sources")]
public class MetricSourceController : ApiControllerBase
{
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

    [HttpPost]
    [Authorize(Permissions.ManageReleaseMetricSources)]
    public async Task<ApiResponse<MetricSourceVm>> CreateAsync(
        Guid envId,
        MetricSourcePayload payload)
    {
        var request = new CreateMetricSource(envId, payload);

        var metricSource = await Mediator.Send(request);
        return Ok(metricSource);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Permissions.ManageReleaseMetricSources)]
    public async Task<ApiResponse<MetricSourceVm>> UpdateAsync(Guid envId, Guid id, MetricSourcePayload payload)
    {
        var request = new UpdateMetricSource(envId, id, payload);

        var metricSource = await Mediator.Send(request);
        return Ok(metricSource);
    }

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

    [HttpDelete("{id:guid}")]
    [Authorize(Permissions.ManageReleaseMetricSources)]
    public async Task<ApiResponse<bool>> DeleteAsync(Guid envId, Guid id)
    {
        var request = new DeleteMetricSource
        {
            EnvId = envId,
            Id = id
        };

        var success = await Mediator.Send(request);
        return Ok(success);
    }
}
