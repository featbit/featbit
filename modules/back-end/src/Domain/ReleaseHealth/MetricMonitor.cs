namespace Domain.ReleaseHealth;

/// <summary>
/// Whether a metric is paused in an environment, for every flag that uses it there. There is one per environment and
/// metric, made with the first source binding and kept when the binding changes. It starts paused: the metric is only
/// collected after someone resumes it.
/// </summary>
public class MetricMonitor : AuditedEntity
{
    public Guid EnvId { get; set; }
    public Guid MetricId { get; set; }
    public bool IsPaused { get; set; }

    public MetricMonitor()
    {
    }

    public MetricMonitor(Guid envId, Guid metricId)
    {
        EnvId = envId;
        MetricId = metricId;
        IsPaused = true;
    }

    /// <summary>
    /// Returns when the metric was last resumed, or null if it was never paused.
    /// </summary>
    public DateTime? GetResumedAt() => UpdatedAt == CreatedAt ? null : UpdatedAt;

    public void Pause()
    {
        IsPaused = true;
        UpdatedAt = DateTime.UtcNow;
    }

    public void Resume()
    {
        // the update time tells when the metric was resumed
        if (!IsPaused)
        {
            return;
        }

        IsPaused = false;
        UpdatedAt = DateTime.UtcNow;
    }
}
