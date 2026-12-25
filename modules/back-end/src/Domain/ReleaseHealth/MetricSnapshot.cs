namespace Domain.ReleaseHealth;

/// <summary>
/// The result of one query the worker ran for an environment and metric, shared by every flag that uses it there.
/// </summary>
public class MetricSnapshot : Entity
{
    /// <summary>
    /// How long a snapshot is kept after its query started.
    /// </summary>
    public static readonly TimeSpan Retention = TimeSpan.FromDays(7);

    /// <summary>
    /// How much older than its query a point can be: a query reads <see cref="MetricSourceBinding.MaxLookback"/> back,
    /// from a start rounded down by up to an hour.
    /// </summary>
    public static readonly TimeSpan MaxPointAge = MetricSourceBinding.MaxLookback + TimeSpan.FromHours(1);

    /// <summary>
    /// The binding that was queried, which tells the environment, metric version, source and query.
    /// </summary>
    public Guid BindingId { get; set; }

    public DateTime QueriedAt { get; set; }

    public DateTime CompletedAt { get; set; }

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

    /// <summary>
    /// Returns the points of one binding's snapshots in a time range, both ends included, oldest first. A time that
    /// several snapshots have a point for is returned once, with the value of the latest query.
    /// </summary>
    public static List<MetricPoint> MergePoints(IEnumerable<MetricSnapshot> snapshots, DateTime from, DateTime to)
    {
        var points = new SortedDictionary<DateTime, MetricPoint>();
        foreach (var point in snapshots.OrderBy(x => x.QueriedAt).SelectMany(x => x.Points))
        {
            if (point.Timestamp >= from && point.Timestamp <= to)
            {
                points[point.Timestamp] = point;
            }
        }

        return points.Values.ToList();
    }
}
