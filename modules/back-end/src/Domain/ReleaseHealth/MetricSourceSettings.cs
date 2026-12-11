namespace Domain.ReleaseHealth;

/// <summary>
/// The metric source settings, stored as one JSON document. Each provider has its own settings class with its own
/// fields; only the one matching the metric source's provider type is set. Add a property here for a new provider.
/// </summary>
public class MetricSourceSettings
{
    /// <summary>
    /// The settings of a Prometheus-compatible metric source.
    /// </summary>
    public PrometheusSettings Prometheus { get; set; }

    /// <summary>
    /// The settings of an Azure Monitor metric source.
    /// </summary>
    public AzureMonitorSettings AzureMonitor { get; set; }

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
