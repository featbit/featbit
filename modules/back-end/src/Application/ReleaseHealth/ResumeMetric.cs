using Application.Bases.Exceptions;
using Application.Services.ReleaseHealth;
using Domain.ReleaseHealth;

namespace Application.ReleaseHealth;

/// <summary>
/// Starts a metric in an environment for the first time, or resumes it after a pause.
/// </summary>
public class ResumeMetric : IRequest<bool>
{
    public Guid EnvId { get; set; }
    public Guid MetricId { get; set; }
}

public class ResumeMetricHandler(IMetricMonitorService monitors) : IRequestHandler<ResumeMetric, bool>
{
    public async ValueTask<bool> Handle(ResumeMetric request, CancellationToken cancellationToken)
    {
        var monitor = await monitors.FindOneAsync(x => x.EnvId == request.EnvId && x.MetricId == request.MetricId);
        if (monitor == null)
        {
            throw new EntityNotFoundException(nameof(MetricMonitor), request.MetricId.ToString());
        }

        monitor.Resume();
        await monitors.UpdateAsync(monitor);

        return true;
    }
}
