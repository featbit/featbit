using Application.Services.ReleaseHealth;

namespace Application.ReleaseHealth;

public class GetMetrics : IRequest<IEnumerable<MetricVm>>
{
    public Guid ProjectId { get; set; }
}

public class GetMetricsHandler(IMetricService service) : IRequestHandler<GetMetrics, IEnumerable<MetricVm>>
{
    public async ValueTask<IEnumerable<MetricVm>> Handle(GetMetrics request, CancellationToken cancellationToken)
    {
        var metrics = await service.GetListAsync(request.ProjectId);

        var metricIds = metrics.Select(x => x.Id).ToArray();
        var currentVersions = (await service.GetCurrentVersionsAsync(metricIds)).ToDictionary(x => x.MetricId);

        return metrics.Select(metric => new MetricVm(metric, currentVersions[metric.Id]));
    }
}
