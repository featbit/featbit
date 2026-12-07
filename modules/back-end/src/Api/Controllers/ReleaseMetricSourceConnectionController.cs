using Application.ReleaseMetricSourceConnections;

namespace Api.Controllers;

[Route("api/v{version:apiVersion}/envs/{envId:guid}/release-metric-source-connections")]
public class ReleaseMetricSourceConnectionController : ApiControllerBase
{
    [HttpGet]
    public async Task<ApiResponse<IEnumerable<MetricSourceConnectionVm>>> GetListAsync(Guid envId)
    {
        var request = new GetMetricSourceConnections
        {
            EnvId = envId
        };

        var connections = await Mediator.Send(request);
        return Ok(connections);
    }

    [HttpGet("{id:guid}")]
    public async Task<ApiResponse<MetricSourceConnectionVm>> GetAsync(Guid envId, Guid id)
    {
        var request = new GetMetricSourceConnection
        {
            EnvId = envId,
            Id = id
        };

        var connection = await Mediator.Send(request);
        return Ok(connection);
    }

    [HttpPost]
    public async Task<ApiResponse<MetricSourceConnectionVm>> CreateAsync(
        Guid envId,
        MetricSourceConnectionPayload payload)
    {
        var request = new CreateMetricSourceConnection(envId, payload);

        var connection = await Mediator.Send(request);
        return Ok(connection);
    }

    [HttpPut("{id:guid}")]
    public async Task<ApiResponse<MetricSourceConnectionVm>> UpdateAsync(
        Guid envId,
        Guid id,
        MetricSourceConnectionPayload payload)
    {
        var request = new UpdateMetricSourceConnection(envId, id, payload);

        var connection = await Mediator.Send(request);
        return Ok(connection);
    }

    [HttpDelete("{id:guid}")]
    public async Task<ApiResponse<bool>> DeleteAsync(Guid envId, Guid id)
    {
        var request = new DeleteMetricSourceConnection
        {
            EnvId = envId,
            Id = id
        };

        var success = await Mediator.Send(request);
        return Ok(success);
    }
}
