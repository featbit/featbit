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

    /// <summary>
    /// The non-sensitive settings of the selected provider, e.g. { "prometheus": { "endpoint": "...", "authentication": { ... } } }.
    /// Secrets go in credential; fields the settings don't define, such as a password here, are ignored.
    /// </summary>
    public MetricSourceSettings Settings { get; set; }

    /// <summary>
    /// The secrets of the selected provider, e.g. { "prometheus": { "password": "..." } }. Write-only: responses never
    /// include it. Leave it out on update to keep the stored credential, which is cleared if the provider type or the
    /// Prometheus endpoint changes.
    /// </summary>
    public MetricSourceCredential Credential { get; set; }
}

public class MetricSourcePayloadValidator : AbstractValidator<MetricSourcePayload>
{
    public MetricSourcePayloadValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithErrorCode(ErrorCodes.Required("name"))
            .MaximumLength(256).WithErrorCode(ErrorCodes.Invalid("name"));

        RuleFor(x => x.ProviderType)
            .Must(MetricSourceProviderTypes.IsDefined)
            .WithErrorCode(ErrorCodes.Invalid("providerType"));

        RuleFor(x => x.Settings)
            .NotNull().WithErrorCode(ErrorCodes.Required("settings"));

        When(x => MetricSourceProviderTypes.IsDefined(x.ProviderType) && x.Settings != null, () =>
        {
            RuleFor(x => x.Settings)
                .Must((payload, settings) => settings.IsValid(payload.ProviderType))
                .WithErrorCode(ErrorCodes.Invalid("settings"));
        });

        When(x => MetricSourceProviderTypes.IsDefined(x.ProviderType) && x.Credential != null, () =>
        {
            RuleFor(x => x.Credential)
                .Must((payload, credential) => credential.IsValid(payload.ProviderType))
                .WithErrorCode(ErrorCodes.Invalid("credential"));
        });
    }
}
