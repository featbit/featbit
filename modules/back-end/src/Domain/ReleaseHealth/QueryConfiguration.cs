namespace Domain.ReleaseHealth;

/// <summary>
/// The query and polling interval stored together on a binding. Only the source's provider is configured.
/// </summary>
public class QueryConfiguration
{
    /// <summary>
    /// The query of a Prometheus-compatible metric source.
    /// </summary>
    public PrometheusQuery Prometheus { get; set; }

    /// <summary>
    /// The query of an Azure Monitor metric source.
    /// </summary>
    public AzureMonitorQuery AzureMonitor { get; set; }

    /// <summary>
    /// How often the metric source is queried: "1m" or "5m".
    /// </summary>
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

    /// <summary>
    /// How often the worker queries the source. Call it only when <see cref="HasValidSyncInterval"/> is true.
    /// </summary>
    public TimeSpan GetSyncInterval() => ToTimeSpan(SyncInterval);

    /// <summary>
    /// What the start of a collected time range is a multiple of: the Prometheus step, so that every query returns the
    /// same timestamps, or an hour for KQL, so that its buckets of up to an hour are read as a whole.
    /// </summary>
    public TimeSpan GetStartAlignment() => Prometheus != null ? ToTimeSpan(Prometheus.Step) : TimeSpan.FromHours(1);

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

    // "1m", "5m" or "15m"
    private static TimeSpan ToTimeSpan(string minutes) => TimeSpan.FromMinutes(int.Parse(minutes[..^1]));
}
