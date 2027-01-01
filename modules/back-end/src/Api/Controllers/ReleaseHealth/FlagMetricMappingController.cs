using Application.ReleaseHealth;
using Domain.Policies;

namespace Api.Controllers.ReleaseHealth;

[Authorize(Permissions.CanAccessEnv)]
[Route("api/v{version:apiVersion}/envs/{envId:guid}/release-health/feature-flags/{key}/metric-mappings")]
public class FlagMetricMappingController : ApiControllerBase
{
    [HttpGet]
    public async Task<ApiResponse<IEnumerable<MetricMappingVm>>> GetListAsync(Guid envId, string key)
    {
        var request = new GetMetricMappings { EnvId = envId, Key = key };
        var mappings = await Mediator.Send(request);

        return Ok(mappings);
    }

    [HttpGet("{id:guid}")]
    public async Task<ApiResponse<MetricMappingVm>> GetAsync(Guid envId, string key, Guid id)
    {
        var request = new GetMetricMapping { EnvId = envId, Key = key, Id = id };
        var mapping = await Mediator.Send(request);

        return Ok(mapping);
    }

    [HttpPost]
    [Authorize(Permissions.UpdateFlagReleaseMetrics)]
    public async Task<ApiResponse<MetricMappingVm>> CreateAsync(
        Guid envId, string key, CreateMetricMappingPayload payload)
    {
        var request = new CreateMetricMapping(envId, key, payload);
        var mapping = await Mediator.Send(request);

        return Ok(mapping);
    }

    [HttpPut("{id:guid}/rules")]
    [Authorize(Permissions.UpdateFlagReleaseMetrics)]
    public async Task<ApiResponse<MetricMappingVm>> UpdateRulesAsync(
        Guid envId, string key, Guid id, UpdateGuardRulesPayload payload)
    {
        var request = new UpdateGuardRules(envId, key, id, payload);
        var mapping = await Mediator.Send(request);

        return Ok(mapping);
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Permissions.UpdateFlagReleaseMetrics)]
    public async Task<ApiResponse<bool>> DeleteAsync(Guid envId, string key, Guid id)
    {
        var request = new DeleteMetricMapping { EnvId = envId, Key = key, Id = id };
        var success = await Mediator.Send(request);

        return Ok(success);
    }
}
