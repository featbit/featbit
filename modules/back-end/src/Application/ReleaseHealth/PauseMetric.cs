using Application.Bases.Exceptions;
using Application.Services.ReleaseHealth;
using Domain.ReleaseHealth;

namespace Application.ReleaseHealth;

/// <summary>
/// Pauses a metric in an environment. It needs neither a source binding nor a flag that uses the metric there.
/// </summary>
public class PauseMetric : IRequest<bool>
{
    public Guid EnvId { get; set; }
    public Guid MetricId { get; set; }
}

public class PauseMetricHandler(
    IEnvironmentService environments,
    IMetricService metrics,
    IMetricMonitorService monitors) : IRequestHandler<PauseMetric, bool>
{
    public async ValueTask<bool> Handle(PauseMetric request, CancellationToken cancellationToken)
    {
        var env = await environments.GetResourceDescriptorAsync(request.EnvId);
        var metric = await metrics.GetAsync(request.MetricId);
        if (metric.ProjectId != env?.Project.Id)
        {
            throw new EntityNotFoundException(nameof(Metric), request.MetricId.ToString());
        }

        var monitor = await monitors.FindOneAsync(x => x.EnvId == request.EnvId && x.MetricId == request.MetricId);
        if (monitor == null)
        {
            monitor = new MetricMonitor(request.EnvId, request.MetricId);
            monitor.Pause();
            await monitors.AddOneAsync(monitor);
        }
        else if (!monitor.IsPaused)
        {
            monitor.Pause();
            await monitors.UpdateAsync(monitor);
        }

        return true;
    }
}
