using Application.ReleaseHealth;

namespace Api.Controllers.ReleaseHealth;

[Route("api/v{version:apiVersion}/envs/{envId:guid}/release-health/metrics/{metricId:guid}/source-binding")]
public class SourceBindingController : ApiControllerBase
{
    /// <returns>The current revision for the metric's current version, or null when it isn't connected.</returns>
    [HttpGet]
    public async Task<ApiResponse<SourceBindingVm>> GetAsync(Guid envId, Guid metricId)
    {
        var request = new GetSourceBinding
        {
            EnvId = envId,
            MetricId = metricId
        };

        var binding = await Mediator.Send(request);
        return Ok(binding);
    }

    [HttpPut]
    public async Task<ApiResponse<SourceBindingVm>> SaveAsync(
        Guid envId,
        Guid metricId,
        SourceBindingPayload payload)
    {
        var request = new SaveSourceBinding(envId, metricId, payload);

        var binding = await Mediator.Send(request);
        return Ok(binding);
    }

    [HttpPost("preview")]
    public async Task<ApiResponse<QueryPreview>> PreviewAsync(
        Guid envId,
        Guid metricId,
        SourceBindingPayload payload)
    {
        var request = new PreviewSourceBinding(envId, metricId, payload);

        var preview = await Mediator.Send(request);
        return Ok(preview);
    }
}
