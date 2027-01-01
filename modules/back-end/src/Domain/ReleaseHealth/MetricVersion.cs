namespace Domain.ReleaseHealth;

/// <summary>
/// One version of a <see cref="Metric"/>, stored inside the metric: what one data point means and which results are
/// accepted. Versions never change once created; a change to either creates the next version.
/// </summary>
public class MetricVersion
{
    /// <summary>
    /// The ID that source bindings refer to.
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// Starts at 1 and goes up by one for each new version of the metric.
    /// </summary>
    public int Version { get; set; }

    /// <summary>
    /// What exactly one data point means, e.g. "the percentage of checkout requests that failed in the last 5 minutes".
    /// </summary>
    public string ResultSemantics { get; set; }

    public MetricResultContract ResultContract { get; set; }

    public DateTime CreatedAt { get; set; }

    public Guid CreatorId { get; set; }

    public MetricVersion(
        int version,
        string resultSemantics,
        MetricResultContract resultContract,
        Guid creatorId)
    {
        // made here rather than by persistence, because a version isn't a row of its own
        Id = Guid.NewGuid();
        Version = version;
        ResultSemantics = resultSemantics;
        ResultContract = resultContract.Normalize();
        CreatedAt = DateTime.UtcNow;
        CreatorId = creatorId;
    }

    /// <summary>
    /// Whether the result semantics and the contract are the same as this version's.
    /// </summary>
    public bool HasSameResult(string resultSemantics, MetricResultContract resultContract)
    {
        return resultSemantics == ResultSemantics && resultContract.IsSameAs(ResultContract);
    }
}
