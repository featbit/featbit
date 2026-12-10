using Application.Services.ReleaseHealth;

namespace Application.ReleaseHealth;

public class GetMetricSources : IRequest<IEnumerable<MetricSourceVm>>
{
    public Guid EnvId { get; set; }
}

public class GetMetricSourcesHandler(IMetricSourceService service)
    : IRequestHandler<GetMetricSources, IEnumerable<MetricSourceVm>>
{
    public async ValueTask<IEnumerable<MetricSourceVm>> Handle(
        GetMetricSources request,
        CancellationToken cancellationToken)
    {
        var metricSources = await service.GetListAsync(request.EnvId);

        return metricSources.Select(metricSource => new MetricSourceVm(metricSource));
    }
}
