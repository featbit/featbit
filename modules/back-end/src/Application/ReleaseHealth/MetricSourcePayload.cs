using Application.Bases;
using Domain.ReleaseHealth;

namespace Application.ReleaseHealth;

public class MetricSourcePayload
{
    /// <summary>
    /// The display name of the metric source.
    /// </summary>
    public string Name { get; set; }

    /// <summary>
    /// The provider type. Can be "prometheus-compatible" or "azure-monitor".
    /// </summary>
    public string ProviderType { get; set; }
}

public class MetricSourcePayloadValidator : AbstractValidator<MetricSourcePayload>
{
    public MetricSourcePayloadValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithErrorCode(ErrorCodes.Required("name"))
            .MaximumLength(256).WithErrorCode(ErrorCodes.Invalid("name"))
            .Must(name => name?.Any(char.IsControl) != true).WithErrorCode(ErrorCodes.Invalid("name"));

        RuleFor(x => x.ProviderType)
            .Must(MetricSourceProviderTypes.IsDefined)
            .WithErrorCode(ErrorCodes.Invalid("providerType"));
    }
}
