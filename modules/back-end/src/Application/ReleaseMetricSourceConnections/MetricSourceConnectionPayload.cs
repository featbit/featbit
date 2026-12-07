using System.Text.Json;
using Application.Bases;
using Domain.ReleaseMetricSourceConnections;

namespace Application.ReleaseMetricSourceConnections;

public class MetricSourceConnectionPayload
{
    /// <summary>
    /// The display name of the connection.
    /// </summary>
    public string Name { get; set; }

    /// <summary>
    /// The provider type. Can be "prometheus-compatible" or "azure-monitor".
    /// </summary>
    public string ProviderType { get; set; }

    /// <summary>
    /// The non-sensitive provider settings, such as the Prometheus endpoint or the Azure Monitor workspace ID.
    /// </summary>
    public JsonElement ProviderConfig { get; set; }

    /// <summary>
    /// The non-sensitive authentication settings, such as the auth type and username. Secrets are not accepted.
    /// </summary>
    public JsonElement Authentication { get; set; }

    public ReleaseMetricSourceConnectionSettings AsSettings() => new(ProviderConfig, Authentication);
}

public class MetricSourceConnectionPayloadValidator : AbstractValidator<MetricSourceConnectionPayload>
{
    public MetricSourceConnectionPayloadValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithErrorCode(ErrorCodes.Required("name"))
            .MaximumLength(256).WithErrorCode(ErrorCodes.Invalid("name"))
            .Must(name => name?.Any(char.IsControl) != true).WithErrorCode(ErrorCodes.Invalid("name"));

        RuleFor(x => x.ProviderType)
            .Must(MetricSourceProviderTypes.IsDefined)
            .WithErrorCode(ErrorCodes.Invalid("providerType"));

        When(x => x.ProviderType == MetricSourceProviderTypes.PrometheusCompatible, () =>
        {
            RuleFor(x => x.ProviderConfig)
                .Must(config => HasOnlyPublicFields(config, "endpoint"))
                .WithErrorCode(ErrorCodes.Invalid("providerConfig"));
            RuleFor(x => x.Authentication)
                .Must(auth => HasOnlyPublicFields(auth, "type", "username"))
                .WithErrorCode(ErrorCodes.Invalid("authentication"));
        });

        When(x => x.ProviderType == MetricSourceProviderTypes.AzureMonitor, () =>
        {
            RuleFor(x => x.ProviderConfig)
                .Must(config => HasOnlyPublicFields(config, "workspaceId"))
                .WithErrorCode(ErrorCodes.Invalid("providerConfig"));
            RuleFor(x => x.Authentication)
                .Must(auth => HasOnlyPublicFields(auth, "mode", "tenantId", "clientId"))
                .WithErrorCode(ErrorCodes.Invalid("authentication"));
        });
    }

    private static bool HasOnlyPublicFields(JsonElement settings, params string[] publicFields)
    {
        if (settings.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        var remainingFields = publicFields.ToHashSet(StringComparer.Ordinal);
        foreach (var field in settings.EnumerateObject())
        {
            if (!remainingFields.Remove(field.Name) || field.Value.ValueKind is JsonValueKind.Object or JsonValueKind.Array)
            {
                return false;
            }

            if (field.NameEquals("endpoint") && field.Value.ValueKind == JsonValueKind.String &&
                !IsPublicEndpoint(field.Value.GetString()))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsPublicEndpoint(string endpoint)
    {
        // User info, query strings and fragments can expose credentials in API responses.
        if (endpoint.Contains('?') || endpoint.Contains('#'))
        {
            return false;
        }

        return !endpoint.Contains('@') ||
            (Uri.TryCreate(endpoint, UriKind.Absolute, out var uri) && uri.Host.Length > 0 && uri.UserInfo.Length == 0);
    }
}
