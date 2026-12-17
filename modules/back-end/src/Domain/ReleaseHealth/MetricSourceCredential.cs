namespace Domain.ReleaseHealth;

/// <summary>
/// The metric source's secrets, encrypted as one JSON document and stored apart from <see cref="MetricSourceSettings"/>.
/// Each provider has its own credential class with its own fields; only the one matching the metric source's
/// provider type is set. Add a property here for a new provider.
/// </summary>
public class MetricSourceCredential
{
    /// <summary>
    /// The credential of a Prometheus-compatible metric source.
    /// </summary>
    public PrometheusCredential Prometheus { get; set; }

    /// <summary>
    /// The credential of an Azure Monitor metric source.
    /// </summary>
    public AzureMonitorCredential AzureMonitor { get; set; }

    public bool IsValid(string providerType)
    {
        var configured = new object[] { Prometheus, AzureMonitor }.Count(x => x != null);
        if (configured != 1)
        {
            return false;
        }

        return providerType switch
        {
            MetricSourceProviderTypes.PrometheusCompatible => Prometheus?.IsValid() == true,
            MetricSourceProviderTypes.AzureMonitor => AzureMonitor?.IsValid() == true,
            _ => false
        };
    }
}

public class PrometheusCredential
{
    /// <summary>
    /// The token for bearer_token authentication.
    /// </summary>
    public string Token { get; set; }

    /// <summary>
    /// The password for basic authentication.
    /// </summary>
    public string Password { get; set; }

    public bool IsValid()
    {
        return !string.IsNullOrWhiteSpace(Token) || !string.IsNullOrWhiteSpace(Password);
    }
}

public class AzureMonitorCredential
{
    /// <summary>
    /// The Microsoft Entra application's client secret.
    /// </summary>
    public string ClientSecret { get; set; }

    public bool IsValid()
    {
        return !string.IsNullOrWhiteSpace(ClientSecret);
    }
}
