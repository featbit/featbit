using Application.Bases;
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
        RuleFor(x => x.Filter.PageIndex)
            .GreaterThanOrEqualTo(0).WithErrorCode(ErrorCodes.Invalid("pageIndex"));

        RuleFor(x => x.Filter.PageSize)
            .InclusiveBetween(1, 100).WithErrorCode(ErrorCodes.Invalid("pageSize"));

        // the services skip PageIndex * PageSize metrics, which must fit in an int
        RuleFor(x => x.Filter)
            .Must(filter => (long)filter.PageIndex * filter.PageSize <= int.MaxValue)
            .WithErrorCode(ErrorCodes.Invalid("pageIndex"));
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
