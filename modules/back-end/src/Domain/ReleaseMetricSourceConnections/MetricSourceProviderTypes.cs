namespace Domain.ReleaseMetricSourceConnections;

public class MetricSourceProviderTypes
{
    public const string PrometheusCompatible = "prometheus-compatible";

    public const string AzureMonitor = "azure-monitor";

    public static readonly string[] All = { PrometheusCompatible, AzureMonitor };

    public static bool IsDefined(string providerType)
    {
        return All.Contains(providerType);
    }
}
