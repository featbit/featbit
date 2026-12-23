using Application.ReleaseHealth;

namespace Api.Controllers.ReleaseHealth;

[Route("api/v{version:apiVersion}/envs/{envId:guid}/release-health/metrics/{metricId:guid}/monitor")]
public class MetricMonitorController : ApiControllerBase
{
    [HttpGet]
    public async Task<ApiResponse<MetricMonitorVm>> GetAsync(Guid envId, Guid metricId)
    {
        var request = new GetMetricMonitor { EnvId = envId, MetricId = metricId };
        var monitor = await Mediator.Send(request);

        return Ok(monitor);
    }

    [HttpPut("pause")]
    public async Task<ApiResponse<bool>> PauseAsync(Guid envId, Guid metricId)
    {
        var request = new PauseMetric { EnvId = envId, MetricId = metricId };
        var success = await Mediator.Send(request);

        return Ok(success);
    }

    [HttpPut("resume")]
    public async Task<ApiResponse<bool>> ResumeAsync(Guid envId, Guid metricId)
    {
        var request = new ResumeMetric { EnvId = envId, MetricId = metricId };
        var success = await Mediator.Send(request);

        return Ok(success);
    }
}
