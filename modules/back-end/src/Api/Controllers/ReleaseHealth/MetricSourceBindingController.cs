using Application.Bases.Models;
using Application.ReleaseHealth;
using Domain.Policies;

namespace Api.Controllers.ReleaseHealth;

[Authorize(Permissions.CanAccessEnv)]
[Route("api/v{version:apiVersion}/envs/{envId:guid}/release-health/metrics/{metricId:guid}/source-binding")]
public class MetricSourceBindingController : ApiControllerBase
{
    [HttpPut]
    [Authorize(Permissions.ManageReleaseMetricSources)]
    public async Task<ApiResponse<SourceBindingVm>> UpsertAsync(
        Guid envId, Guid metricId, SourceBindingPayload payload)
    {
        var request = new UpsertSourceBinding(envId, metricId, payload);
        var binding = await Mediator.Send(request);

        return Ok(binding);
    }

    [HttpGet]
    public async Task<ApiResponse<SourceBindingVm>> GetAsync(Guid envId, Guid metricId)
    {
        var request = new GetSourceBinding { EnvId = envId, MetricId = metricId };
        var binding = await Mediator.Send(request);

        return Ok(binding);
    }

    [HttpPost("preview")]
    [Authorize(Permissions.ManageReleaseMetricSources)]
    public async Task<ApiResponse<PreviewResult>> PreviewAsync(
        Guid envId, Guid metricId, SourceBindingPayload payload)
    {
        var request = new PreviewSourceBinding(envId, metricId, payload);
        var result = await Mediator.Send(request);

        return Ok(result);
    }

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
