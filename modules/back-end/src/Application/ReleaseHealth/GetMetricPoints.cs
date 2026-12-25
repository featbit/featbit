using Application.Bases;
using Application.Bases.Exceptions;
using Application.Services.ReleaseHealth;
using Domain.ReleaseHealth;

namespace Application.ReleaseHealth;

public class GetMetricPoints : IRequest<ICollection<BindingPointsVm>>
{
    public Guid EnvId { get; set; }
    public Guid MetricId { get; set; }
    public MetricPointFilter Filter { get; set; }
}

public class GetMetricPointsValidator : AbstractValidator<GetMetricPoints>
{
    // later times don't fit in a DateTime once MetricSnapshot.MaxPointAge is added
    private static readonly long MaxTo = DateTimeOffset.MaxValue.AddDays(-1).ToUnixTimeMilliseconds();

    public GetMetricPointsValidator()
    {
        RuleFor(x => x.Filter.From)
            .NotNull().WithErrorCode(ErrorCodes.Required("from"))
            .GreaterThan(0).WithErrorCode(ErrorCodes.Invalid("from"));

        RuleFor(x => x.Filter.To)
            .NotNull().WithErrorCode(ErrorCodes.Required("to"))
            .LessThanOrEqualTo(MaxTo).WithErrorCode(ErrorCodes.Invalid("to"));

        RuleFor(x => x.Filter.To)
            .Must((request, to) =>
                to >= request.Filter.From && to - request.Filter.From <= MetricSnapshot.Retention.TotalMilliseconds)
            .When(x => x.Filter.From.HasValue && x.Filter.To.HasValue)
            .WithErrorCode(ErrorCodes.Invalid("to"));
    }
}

public class GetMetricPointsHandler(
    IMetricService metrics,
    IMetricSourceBindingService bindings,
    IMetricSnapshotService snapshots) : IRequestHandler<GetMetricPoints, ICollection<BindingPointsVm>>
{
    public async ValueTask<ICollection<BindingPointsVm>> Handle(
        GetMetricPoints request, CancellationToken cancellationToken)
    {
        var history = await bindings.FindManyAsync(x => x.EnvId == request.EnvId && x.MetricId == request.MetricId);
        if (history.Count == 0)
        {
            throw new EntityNotFoundException(nameof(MetricSourceBinding), request.MetricId.ToString());
        }

        var metric = await metrics.GetAsync(request.MetricId);
        var versions = metric.Versions.ToDictionary(x => x.Id, x => x.Version);

        var from = DateTimeOffset.FromUnixTimeMilliseconds(request.Filter.From!.Value).UtcDateTime;
        var to = DateTimeOffset.FromUnixTimeMilliseconds(request.Filter.To!.Value).UtcDateTime;

        // a point can be in the snapshots of queries that ran after the end of the range
        var lastQueriedAt = to + MetricSnapshot.MaxPointAge;
        var bindingIds = history.Select(x => x.Id).ToArray();
        var found = await snapshots.FindManyAsync(
            x => bindingIds.Contains(x.BindingId) && x.QueriedAt >= from && x.QueriedAt <= lastQueriedAt
        );
        var snapshotsByBinding = found.ToLookup(x => x.BindingId);

        return history
            .OrderBy(x => x.CreatedAt)
            .Select(x => new BindingPointsVm
            {
                BindingId = x.Id,
                MetricVersion = versions[x.MetricVersionId],
                Revision = x.Revision,
                CreatedAt = x.CreatedAt,
                Points = MetricSnapshot.MergePoints(snapshotsByBinding[x.Id], from, to)
            })
            .Where(x => x.Points.Count > 0)
            .ToList();
    }
}
