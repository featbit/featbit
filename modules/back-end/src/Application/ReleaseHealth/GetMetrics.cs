using Application.Bases.Models;
using Application.Services.ReleaseHealth;

namespace Application.ReleaseHealth;

public class GetMetrics : IRequest<PagedResult<MetricVm>>
{
    public Guid ProjectId { get; set; }

    public MetricFilter Filter { get; set; }
}

public class GetMetricsValidator : AbstractValidator<GetMetrics>
{
    public GetMetricsValidator()
    {
        RuleFor(x => x.Filter).SetValidator(new PagedRequestValidator());
    }
}

public class GetMetricsHandler(IMetricService service) : IRequestHandler<GetMetrics, PagedResult<MetricVm>>
{
    public async ValueTask<PagedResult<MetricVm>> Handle(GetMetrics request, CancellationToken cancellationToken)
    {
        var metrics = await service.GetListAsync(request.ProjectId, request.Filter);

        return metrics.Select(metric => new MetricVm(metric, includeVersions: false));
    }
}
