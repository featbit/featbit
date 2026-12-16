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
    }
}
