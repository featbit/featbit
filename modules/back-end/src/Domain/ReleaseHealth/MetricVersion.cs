namespace Domain.ReleaseHealth;

/// <summary>
/// One version of a <see cref="Metric"/>: what one data point means and which results are accepted. Versions never
/// change once created; a change to either creates the next version.
/// </summary>
public class MetricVersion : Entity
{
    public Guid MetricId { get; set; }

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
        Guid metricId,
        int version,
        string resultSemantics,
        MetricResultContract resultContract,
        Guid creatorId)
    {
        MetricId = metricId;
        Version = version;
        ResultSemantics = resultSemantics;
        ResultContract = resultContract.Normalize();
        CreatedAt = DateTime.UtcNow;
        CreatorId = creatorId;
    }

    /// <summary>
    /// Returns the next version if the result semantics or the contract differ from this one, otherwise null.
    /// </summary>
    public MetricVersion Next(string resultSemantics, MetricResultContract resultContract, Guid creatorId)
    {
        if (resultSemantics == ResultSemantics && resultContract.IsSameAs(ResultContract))
        {
            return null;
        }

        return new MetricVersion(MetricId, Version + 1, resultSemantics, resultContract, creatorId);
    }
}
