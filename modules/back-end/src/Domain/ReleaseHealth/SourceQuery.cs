namespace Domain.ReleaseHealth;

/// <summary>
/// The query a source binding runs, stored as one JSON document. Each provider has its own query class; only the
/// one matching the metric source's provider type is set. Add a property here for a new provider.
/// </summary>
public class SourceQuery
{
    /// <summary>
    /// The query of a Prometheus-compatible metric source.
    /// </summary>
    public PrometheusQuery Prometheus { get; set; }

    /// <summary>
    /// Whether exactly the query of the provider type is set, and it is valid.
    /// </summary>
    public bool IsValid(string providerType)
    {
        return providerType switch
        {
            MetricSourceProviderTypes.PrometheusCompatible => Prometheus?.IsValid() == true,
            _ => false
        };
    }

    public bool IsSameAs(SourceQuery other)
    {
        return Prometheus?.IsSameAs(other.Prometheus) ?? other.Prometheus == null;
    }

    public SourceQuery Normalize()
    {
        Prometheus?.Normalize();
        return this;
    }
}
