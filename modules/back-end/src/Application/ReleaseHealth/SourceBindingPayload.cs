using Application.Bases;
using Domain.ReleaseHealth;

namespace Application.ReleaseHealth;

public class SourceBindingPayload
{
    /// <summary>
    /// The metric source in the route's environment.
    /// </summary>
    public Guid MetricSourceId { get; set; }

    /// <summary>
    /// The source's provider query and sync interval, e.g.
    /// { "prometheus": { "promql": "sum(up)", "step": "1m" }, "syncInterval": "5m" }.
    /// </summary>
    public QueryConfiguration QueryConfiguration { get; set; }
}

public class SourceBindingPayloadValidator : AbstractValidator<SourceBindingPayload>
{
    public SourceBindingPayloadValidator()
    {
        RuleFor(x => x.MetricSourceId)
            .NotEmpty().WithErrorCode(ErrorCodes.Required("metricSourceId"));

        RuleFor(x => x.QueryConfiguration)
            .Must(config => config?.HasValidQuery() == true)
            .WithErrorCode(ErrorCodes.Invalid("queryConfiguration"));

        RuleFor(x => x.QueryConfiguration)
            .Must(config => config.HasValidSyncInterval())
            .When(x => x.QueryConfiguration != null)
            .WithErrorCode(ErrorCodes.Invalid("syncInterval"));
    }
}
