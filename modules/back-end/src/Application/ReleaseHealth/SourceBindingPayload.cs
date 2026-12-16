using Application.Bases;
using Domain.ReleaseHealth;

namespace Application.ReleaseHealth;

public class SourceBindingPayload
{
    /// <summary>
    /// The metric version the query is for. It must be the metric's current version.
    /// </summary>
    public Guid MetricVersionId { get; set; }

    /// <summary>
    /// The metric source of the environment that the query runs on.
    /// </summary>
    public Guid MetricSourceId { get; set; }

    /// <summary>
    /// The query for the metric source's provider, e.g.
    /// { "prometheus": { "promql": "...", "step": "1m", "syncInterval": "1m" } }.
    /// </summary>
    public SourceQuery Query { get; set; }
}

public class SourceBindingPayloadValidator : AbstractValidator<SourceBindingPayload>
{
    public SourceBindingPayloadValidator()
    {
        RuleFor(x => x.MetricVersionId)
            .NotEmpty().WithErrorCode(ErrorCodes.Required("metricVersionId"));

        RuleFor(x => x.MetricSourceId)
            .NotEmpty().WithErrorCode(ErrorCodes.Required("metricSourceId"));

        // whether it fits the metric source's provider is checked once the metric source is read
        RuleFor(x => x.Query)
            .NotNull().WithErrorCode(ErrorCodes.Required("query"))
            .Must(query => MetricSourceProviderTypes.All.Any(query.IsValid))
            .WithErrorCode(ErrorCodes.Invalid("query"));
    }
}
