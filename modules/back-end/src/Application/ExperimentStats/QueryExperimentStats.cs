using System.Text.Json.Serialization;
using Application.Bases;

namespace Application.ExperimentStats;

public class QueryExperimentStats : IRequest<ExperimentStatsVm>
{
    // Only internal run analysis may refresh assignments.
    [JsonIgnore]
    public Guid? RunId { get; set; }
    public Guid EnvId { get; set; }
    public string FlagKey { get; set; }
    public string MetricEvent { get; set; }
    public string StartDate { get; set; }
    public string EndDate { get; set; }
    public DateTime? StartTime { get; set; }
    public DateTime? EndTime { get; set; }
    public string MetricType { get; set; }
    public string MetricAgg { get; set; }
    public double? TrafficPercent { get; set; }
    public int? TrafficOffset { get; set; }
    public string LayerId { get; set; }
    public string ControlVariant { get; set; }
    public string[] TreatmentVariants { get; set; } = [];
    public string LayerKey { get; set; }
    public string AllocationKeySelector { get; set; }
    public double? SliceStart { get; set; }
    public double? SliceEnd { get; set; }
    public string AllocationPlan { get; set; }
    public string AssignmentUnitSelector { get; set; }
    public double? LayerTrafficPercent { get; set; }
    public string AnalysisSamplingPlan { get; set; }
}

public class QueryExperimentStatsValidator : AbstractValidator<QueryExperimentStats>
{
    private static readonly string[] MetricTypes = ["binary", "numeric"];
    private static readonly string[] MetricAggs = ["once", "count", "sum", "average"];

    public QueryExperimentStatsValidator()
    {
        RuleFor(x => x.FlagKey)
            .NotEmpty().WithErrorCode(ErrorCodes.Required("flagKey"));

        RuleFor(x => x.MetricEvent)
            .NotEmpty().WithErrorCode(ErrorCodes.Required("metricEvent"));

        RuleFor(x => x.StartDate)
            .NotEmpty().WithErrorCode(ErrorCodes.Required("startDate"))
            .Must(BeDateOnly).WithErrorCode(ErrorCodes.Invalid("startDate"));

        RuleFor(x => x.EndDate)
            .NotEmpty().WithErrorCode(ErrorCodes.Required("endDate"))
            .Must(BeDateOnly).WithErrorCode(ErrorCodes.Invalid("endDate"));

        RuleFor(x => x)
            .Must(x => DateOnly.ParseExact(x.EndDate, "yyyy-MM-dd") >= DateOnly.ParseExact(x.StartDate, "yyyy-MM-dd"))
            .When(x => BeDateOnly(x.StartDate) && BeDateOnly(x.EndDate))
            .WithErrorCode(ErrorCodes.Invalid("endDate"));

        RuleFor(x => x.MetricType)
            .NotEmpty().WithErrorCode(ErrorCodes.Required("metricType"))
            .Must(x => MetricTypes.Contains(x)).WithErrorCode(ErrorCodes.Invalid("metricType"));

        RuleFor(x => x.MetricAgg)
            .NotEmpty().WithErrorCode(ErrorCodes.Required("metricAgg"))
            .Must(x => MetricAggs.Contains(x)).WithErrorCode(ErrorCodes.Invalid("metricAgg"));

        RuleFor(x => x.TrafficPercent)
            .InclusiveBetween(1, 100).WithErrorCode(ErrorCodes.Invalid("trafficPercent"))
            .When(x => x.TrafficPercent.HasValue);

        RuleFor(x => x.TrafficOffset)
            .InclusiveBetween(0, 99).WithErrorCode(ErrorCodes.Invalid("trafficOffset"))
            .When(x => x.TrafficOffset.HasValue);

        RuleFor(x => x.SliceStart)
            .InclusiveBetween(0, 100).WithErrorCode(ErrorCodes.Invalid("sliceStart"))
            .When(x => x.SliceStart.HasValue);

        RuleFor(x => x.SliceEnd)
            .InclusiveBetween(0, 100).WithErrorCode(ErrorCodes.Invalid("sliceEnd"))
            .When(x => x.SliceEnd.HasValue);

        RuleFor(x => x)
            .Must(x => !x.SliceStart.HasValue || !x.SliceEnd.HasValue || x.SliceEnd > x.SliceStart)
            .WithErrorCode(ErrorCodes.Invalid("sliceEnd"));

        RuleFor(x => x.LayerTrafficPercent)
            .InclusiveBetween(0d, 100d).WithErrorCode(ErrorCodes.Invalid("layerTrafficPercent"))
            .When(x => x.LayerTrafficPercent.HasValue);
    }

    private static bool BeDateOnly(string value)
    {
        return DateOnly.TryParseExact(value, "yyyy-MM-dd", out _);
    }
}

public class QueryExperimentStatsHandler(IExperimentStatsService service)
    : IRequestHandler<QueryExperimentStats, ExperimentStatsVm>
{
    public async ValueTask<ExperimentStatsVm> Handle(QueryExperimentStats request, CancellationToken cancellationToken)
    {
        return await service.QueryAsync(request);
    }
}
