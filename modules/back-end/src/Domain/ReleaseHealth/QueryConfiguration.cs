namespace Domain.ReleaseHealth;

/// <summary>
/// The query and polling interval stored together on a binding. Only the source's provider is configured.
/// </summary>
public class QueryConfiguration
{
    public PrometheusQuery Prometheus { get; set; }
    public AzureMonitorQuery AzureMonitor { get; set; }
    public string SyncInterval { get; set; }

    public bool HasValidQuery()
    {
        return (Prometheus, AzureMonitor) switch
        {
            ({ } prometheus, null) => prometheus.IsValid(),
            (null, { } azureMonitor) => azureMonitor.IsValid(),
            _ => false
        };
    }

    public bool HasValidSyncInterval() => SyncInterval is "1m" or "5m";

    public bool MatchesProvider(string providerType)
    {
        return providerType switch
        {
            MetricSourceProviderTypes.PrometheusCompatible => Prometheus != null && AzureMonitor == null,
            MetricSourceProviderTypes.AzureMonitor => AzureMonitor != null && Prometheus == null,
            _ => false
        };
    }

    public bool IsSameAs(QueryConfiguration other)
    {
        // QueryMode is fixed by the server. Preserve the query text exactly as the user wrote it.
        return SyncInterval == other.SyncInterval &&
               Prometheus?.Promql == other.Prometheus?.Promql &&
               Prometheus?.Step == other.Prometheus?.Step &&
               AzureMonitor?.Kql == other.AzureMonitor?.Kql;
    }
}
