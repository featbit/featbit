using Application.Bases.Exceptions;
using Application.Services.ReleaseHealth;
using Domain.ReleaseHealth;

namespace Application.ReleaseHealth;

public class ResumeMetric : IRequest<bool>
{
    public Guid EnvId { get; set; }
    public Guid MetricId { get; set; }
}

public class ResumeMetricHandler(
    IEnvironmentService environments,
    IMetricService metrics,
    IMetricMonitorService monitors) : IRequestHandler<ResumeMetric, bool>
{
    public async ValueTask<bool> Handle(ResumeMetric request, CancellationToken cancellationToken)
    {
        var env = await environments.GetResourceDescriptorAsync(request.EnvId);
        var metric = await metrics.GetAsync(request.MetricId);
        if (metric.ProjectId != env?.Project.Id)
        {
            throw new EntityNotFoundException(nameof(Metric), request.MetricId.ToString());
        }

        var monitor = await monitors.FindOneAsync(x => x.EnvId == request.EnvId && x.MetricId == request.MetricId);
        if (monitor is { IsPaused: true })
        {
            monitor.Resume();
            await monitors.UpdateAsync(monitor);
        }

        return true;
    }
}
