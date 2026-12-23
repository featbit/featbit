using Application.Bases.Exceptions;
using Application.Services.ReleaseHealth;
using Domain.ReleaseHealth;

namespace Application.ReleaseHealth;

public class GetMetricMonitor : IRequest<MetricMonitorVm>
{
    public Guid EnvId { get; set; }
    public Guid MetricId { get; set; }
}

public class GetMetricMonitorHandler(
    IMetricService metrics,
    IMetricSourceBindingService bindings,
    IFlagMetricMappingService mappings,
    IMetricMonitorService monitors) : IRequestHandler<GetMetricMonitor, MetricMonitorVm>
{
    public async ValueTask<MetricMonitorVm> Handle(GetMetricMonitor request, CancellationToken cancellationToken)
    {
        var monitor = await monitors.FindOneAsync(x => x.EnvId == request.EnvId && x.MetricId == request.MetricId);
        if (monitor == null)
        {
            throw new EntityNotFoundException(nameof(MetricMonitor), request.MetricId.ToString());
        }

        var metric = await metrics.GetAsync(request.MetricId);

        // only the versions the environment has a binding for have a revision
        var versionIds = metric.Versions.Select(x => x.Id).ToArray();
        var revisions = await bindings.GetCurrentRevisionsAsync(request.EnvId, versionIds);
        var version = metric.GetVersionInUse(revisions.Keys);
        var binding = version == null ? null : await bindings.GetCurrentAsync(request.EnvId, version.Id);

        return new MetricMonitorVm
        {
            IsPaused = monitor.IsPaused,
            FlagCount = await mappings.CountAsync(x => x.EnvId == request.EnvId && x.MetricId == request.MetricId),
            MetricVersion = version?.Version,
            SourceBinding = binding == null ? null : new SourceBindingVm(binding, isCurrent: true)
        };
    }
}
