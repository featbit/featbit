using Application.Bases.Exceptions;
using Application.Services.ReleaseHealth;
using Domain.ReleaseHealth;

namespace Application.ReleaseHealth;

/// <summary>
/// Pauses a metric in an environment, for every flag that uses it there. The environment must have a source binding for it.
/// </summary>
public class PauseMetric : IRequest<bool>
{
    public Guid EnvId { get; set; }
    public Guid MetricId { get; set; }
}

public class PauseMetricHandler(IMetricMonitorService monitors) : IRequestHandler<PauseMetric, bool>
{
    public async ValueTask<bool> Handle(PauseMetric request, CancellationToken cancellationToken)
    {
        var monitor = await monitors.FindOneAsync(x => x.EnvId == request.EnvId && x.MetricId == request.MetricId);
        if (monitor == null)
        {
            throw new EntityNotFoundException(nameof(MetricMonitor), request.MetricId.ToString());
        }

        monitor.Pause();
        await monitors.UpdateAsync(monitor);

        return true;
    }
}
