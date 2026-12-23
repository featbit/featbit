namespace Domain.ReleaseHealth;

/// <summary>
/// The result of one query the worker ran for an environment and metric, shared by every flag that uses it there.
/// </summary>
public class MetricSnapshot : Entity
{
    /// <summary>
    /// The binding that was queried, which tells the environment, metric version, source and query.
    /// </summary>
    public Guid BindingId { get; set; }

    public DateTime QueriedAt { get; set; }

    public DateTime CompletedAt { get; set; }

    /// <summary>
    /// <see cref="QueryStatuses.Succeeded"/> or <see cref="QueryStatuses.Failed"/>.
    /// </summary>
    public string Status { get; set; }

    /// <summary>
    /// A fixed reason that never includes provider errors. Null when the query succeeded.
    /// </summary>
    public string FailureReason { get; set; }

    /// <summary>
    /// The points, oldest first. Empty when the query failed. Each query reads the end of the previous range again: when
    /// two snapshots have a point for the same time, the later one is right.
    /// </summary>
    public List<MetricPoint> Points { get; set; } = [];

    public MetricSnapshot()
    {
    }

    public MetricSnapshot(Guid bindingId, DateTime queriedAt, string failureReason, List<MetricPoint> points)
    {
        BindingId = bindingId;
        QueriedAt = queriedAt;
        CompletedAt = DateTime.UtcNow;
        Status = failureReason == null ? QueryStatuses.Succeeded : QueryStatuses.Failed;
        FailureReason = failureReason;
        Points = failureReason == null ? points : [];
    }
}
