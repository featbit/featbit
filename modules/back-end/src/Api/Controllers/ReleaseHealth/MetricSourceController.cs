using Application.ReleaseHealth;

namespace Api.Controllers.ReleaseHealth;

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
    public async Task<ApiResponse<MetricSourceVm>> GetAsync(Guid id)
    {
        var request = new GetMetricSource
        {
            Id = id
        };

        var metricSource = await Mediator.Send(request);
        return Ok(metricSource);
    }

    [HttpPost]
    public async Task<ApiResponse<MetricSourceVm>> CreateAsync(
        Guid envId,
        MetricSourcePayload payload)
    {
        var request = new CreateMetricSource(envId, payload);

        var metricSource = await Mediator.Send(request);
        return Ok(metricSource);
    }

    [HttpPut("{id:guid}")]
    public async Task<ApiResponse<MetricSourceVm>> UpdateAsync(Guid id, MetricSourcePayload payload)
    {
        var request = new UpdateMetricSource(id, payload);

        var metricSource = await Mediator.Send(request);
        return Ok(metricSource);
    }

    [HttpPost("{id:guid}/test")]
    public async Task<ApiResponse<ConnectionTestResult>> TestAsync(Guid id)
    {
        var request = new TestMetricSource
        {
            Id = id
        };

        var result = await Mediator.Send(request);
        return Ok(result);
    }

    [HttpDelete("{id:guid}")]
    public async Task<ApiResponse<bool>> DeleteAsync(Guid id)
    {
        var request = new DeleteMetricSource
        {
            Id = id
        };

        var success = await Mediator.Send(request);
        return Ok(success);
    }
}
