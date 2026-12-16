using Application.Services.ReleaseHealth;

namespace Application.ReleaseHealth;

public class GetMetric : IRequest<MetricVm>
{
    public Guid Id { get; set; }
}

public class GetMetricHandler(IMetricService service) : IRequestHandler<GetMetric, MetricVm>
{
    public async ValueTask<MetricVm> Handle(GetMetric request, CancellationToken cancellationToken)
    {
        var metric = await service.GetAsync(request.Id);

        return new MetricVm(metric, includeVersions: true);
    }
}
