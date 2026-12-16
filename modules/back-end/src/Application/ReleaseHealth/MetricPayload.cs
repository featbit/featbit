using Application.Bases;
using Domain.ReleaseHealth;

namespace Application.ReleaseHealth;

public class MetricPayload
{
    /// <summary>
    /// The display name of the metric.
    /// </summary>
    public string Name { get; set; }

    /// <summary>
    /// What the metric is for. Optional.
    /// </summary>
    public string Description { get; set; }

    /// <summary>
    /// "impact", "quality" or "reliability"; null for none. Only for organizing and filtering metrics.
    /// </summary>
    public string Category { get; set; }

    /// <summary>
    /// The default number of decimal places shown in the UI, from 0 to 6. Defaults to 2.
    /// </summary>
    public int FractionDigits { get; set; } = 2;

    /// <summary>
    /// What exactly one data point means, e.g. "the percentage of checkout requests that failed in the last 5 minutes".
    /// A change creates a new metric version.
    /// </summary>
    public string ResultSemantics { get; set; }

    /// <summary>
    /// The measurement kind, unit and optional minimum and maximum of the values, e.g.
    /// { "measurementKind": "ratio", "unit": { "kind": "percent" }, "constraints": { "minimum": 0, "maximum": 100 } }.
    /// The other contract fields are fixed and set by the server. A change creates a new metric version.
    /// </summary>
    public MetricResultContract ResultContract { get; set; }
}

public class MetricPayloadValidator : AbstractValidator<MetricPayload>
{
    public MetricPayloadValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithErrorCode(ErrorCodes.Required("name"))
            .MaximumLength(256).WithErrorCode(ErrorCodes.Invalid("name"));

        RuleFor(x => x.Description)
            .MaximumLength(1024).WithErrorCode(ErrorCodes.Invalid("description"));

        RuleFor(x => x.Category)
            .Must(MetricCategories.IsDefined)
            .When(x => x.Category != null)
            .WithErrorCode(ErrorCodes.Invalid("category"));

        RuleFor(x => x.FractionDigits)
            .InclusiveBetween(0, 6).WithErrorCode(ErrorCodes.Invalid("fractionDigits"));

        RuleFor(x => x.ResultSemantics)
            .NotEmpty().WithErrorCode(ErrorCodes.Required("resultSemantics"))
            .MaximumLength(1024).WithErrorCode(ErrorCodes.Invalid("resultSemantics"))
            // it must say what a data point means, which the name alone doesn't
            .Must((payload, semantics) =>
                !string.Equals(semantics?.Trim(), payload.Name?.Trim(), StringComparison.OrdinalIgnoreCase))
            .WithErrorCode(ErrorCodes.Invalid("resultSemantics"));

        RuleFor(x => x.ResultContract)
            .NotNull().WithErrorCode(ErrorCodes.Required("resultContract"));

        When(x => x.ResultContract != null, () =>
        {
            RuleFor(x => x.ResultContract.MeasurementKind)
                .Must(MeasurementKinds.IsDefined)
                .WithErrorCode(ErrorCodes.Invalid("measurementKind"));

            RuleFor(x => x.ResultContract)
                .Must(contract => contract.HasSupportedUnit())
                .When(x => MeasurementKinds.IsDefined(x.ResultContract.MeasurementKind))
                .WithErrorCode(ErrorCodes.Invalid("unit"));

            RuleFor(x => x.ResultContract)
                .Must(contract => contract.HasValidConstraints())
                .When(x => x.ResultContract.HasSupportedUnit())
                .WithErrorCode(ErrorCodes.Invalid("constraints"));
        });
    }
}
