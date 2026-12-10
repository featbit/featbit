using Application.Services.ReleaseHealth;

namespace Application.ReleaseHealth;

public class GetMetricSource : IRequest<MetricSourceVm>
{
    public Guid Id { get; set; }
}

public class GetMetricSourceHandler(IMetricSourceService service)
    : IRequestHandler<GetMetricSource, MetricSourceVm>
{
    public async ValueTask<MetricSourceVm> Handle(
        GetMetricSource request,
        CancellationToken cancellationToken)
    {
        var metricSource = await service.GetAsync(request.Id);

        return new MetricSourceVm(metricSource);
    }
}
