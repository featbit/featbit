namespace Domain.ReleaseHealth;

/// <summary>
/// One revision of an environment's source for a metric version. The highest revision is current.
/// Only the worker's query state changes after insertion.
/// </summary>
public class MetricSourceBinding : Entity
{
    /// <summary>
    /// How far back the worker reads when there is no recent successful query to continue from.
    /// </summary>
    public static readonly TimeSpan MaxLookback = TimeSpan.FromHours(1);

    // reads the end of the previous range again, for data that reached the provider late
    private static readonly TimeSpan Overlap = TimeSpan.FromMinutes(10);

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

    /// <summary>
    /// Whether the worker has to query the source: once in every sync interval, counted from the full hour.
    /// </summary>
    public bool IsDue(DateTime now)
    {
        return LastQueriedAt == null || LastQueriedAt < Floor(now, QueryConfiguration.GetSyncInterval());
    }

    /// <summary>
    /// The start of the time range the worker reads: shortly before the last successful query, but at most
    /// <see cref="MaxLookback"/> ago, rounded down to <see cref="QueryConfiguration.GetStartAlignment"/>.
    /// </summary>
    public DateTime GetQueryStart(DateTime now, DateTime? lastSucceededAt)
    {
        var start = now - MaxLookback;
        if (lastSucceededAt - Overlap > start)
        {
            start = lastSucceededAt.Value - Overlap;
        }

        return Floor(start, QueryConfiguration.GetStartAlignment());
    }

    private static DateTime Floor(DateTime time, TimeSpan unit) => time.AddTicks(-(time.Ticks % unit.Ticks));
}
