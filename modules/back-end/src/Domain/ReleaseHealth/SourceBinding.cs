namespace Domain.ReleaseHealth;

/// <summary>
/// One revision of where a metric version's data comes from in an environment: the metric source and the query run
/// on it. Revisions never change their source or query; a change adds the next revision, and the one with the
/// highest number is current.
/// </summary>
public class SourceBinding : Entity
{
    public Guid EnvId { get; set; }

    public Guid MetricId { get; set; }

    public Guid MetricVersionId { get; set; }

    public Guid MetricSourceId { get; set; }

    /// <summary>
    /// Starts at 1 for each environment and metric version, and goes up by one for each change.
    /// </summary>
    public int Revision { get; set; }

    public SourceQuery Query { get; set; }

    /// <summary>
    /// One of <see cref="QueryStatuses"/>, the state of the last scheduled query that used this revision.
    /// </summary>
    public string QueryStatus { get; set; }

    /// <summary>
    /// When a scheduled query last used this revision. Null until the first one.
    /// </summary>
    public DateTime? LastQueriedAt { get; set; }

    public DateTime CreatedAt { get; set; }

    public Guid CreatorId { get; set; }

    public SourceBinding(
        Guid envId,
        Guid metricId,
        Guid metricVersionId,
        Guid metricSourceId,
        int revision,
        SourceQuery query,
        Guid creatorId)
    {
        EnvId = envId;
        MetricId = metricId;
        MetricVersionId = metricVersionId;
        MetricSourceId = metricSourceId;
        Revision = revision;
        Query = query.Normalize();
        QueryStatus = QueryStatuses.NotQueried;
        CreatedAt = DateTime.UtcNow;
        CreatorId = creatorId;
    }

    /// <summary>
    /// Whether this revision already uses the metric source and the query.
    /// </summary>
    public bool HasSameSource(Guid metricSourceId, SourceQuery query)
    {
        return MetricSourceId == metricSourceId && Query.IsSameAs(query);
    }
}
