namespace Domain.ReleaseHealth;

/// <summary>
/// One revision of an environment's source for a metric version. The highest revision is current.
/// Only the worker's query state changes after insertion.
/// </summary>
public class MetricSourceBinding : Entity
{
    public Guid EnvId { get; set; }
    public Guid MetricId { get; set; }
    public Guid MetricVersionId { get; set; }
    public Guid MetricSourceId { get; set; }
    public QueryConfiguration QueryConfiguration { get; set; }
    public DateTime CreatedAt { get; set; }
    public int Revision { get; set; }
    public string QueryStatus { get; set; }
    public DateTime? LastQueriedAt { get; set; }

    public MetricSourceBinding()
    {
    }

    public MetricSourceBinding(
        Guid envId, Guid metricId, Guid metricVersionId, Guid metricSourceId, QueryConfiguration queryConfiguration,
        int revision)
    {
        EnvId = envId;
        MetricId = metricId;
        MetricVersionId = metricVersionId;
        MetricSourceId = metricSourceId;
        QueryConfiguration = queryConfiguration;
        if (QueryConfiguration.Prometheus != null)
        {
            QueryConfiguration.Prometheus.QueryMode = "range";
        }

        CreatedAt = DateTime.UtcNow;
        Revision = revision;
        QueryStatus = QueryStatuses.NotQueried;
    }

    public bool HasSameConfiguration(Guid metricSourceId, QueryConfiguration queryConfiguration)
    {
        return MetricSourceId == metricSourceId && QueryConfiguration.IsSameAs(queryConfiguration);
    }
}
