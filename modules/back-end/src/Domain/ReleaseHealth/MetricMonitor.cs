namespace Domain.ReleaseHealth;

/// <summary>
/// Whether a metric is paused in an environment, for every flag that uses it there. There is at most one per environment
/// and metric, made the first time it is paused: a metric without one isn't paused.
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
    }

    public void Pause()
    {
        IsPaused = true;
        UpdatedAt = DateTime.UtcNow;
    }

    public void Resume()
    {
        IsPaused = false;
        UpdatedAt = DateTime.UtcNow;
    }
}
