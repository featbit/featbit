using Application.Services.ReleaseHealth;

namespace Application.ReleaseHealth;

public class GetMetricSource : IRequest<MetricSourceVm>
{
    public Guid EnvId { get; set; }
    public Guid Id { get; set; }
}

public class GetMetricSourceHandler(IMetricSourceService service)
    : IRequestHandler<GetMetricSource, MetricSourceVm>
{
    public async ValueTask<MetricSourceVm> Handle(
        GetMetricSource request,
        CancellationToken cancellationToken)
    {
        var metricSource = await service.GetAsync(request.EnvId, request.Id);

        return new MetricSourceVm(metricSource);
    }
}
