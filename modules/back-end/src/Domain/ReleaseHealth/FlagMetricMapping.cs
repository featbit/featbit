namespace Domain.ReleaseHealth;

/// <summary>
/// A feature flag's use of a metric in the flag's environment. There is at most one per flag and metric. It names no
/// metric version: the environment's source bindings decide which version is collected.
/// </summary>
public class FlagMetricMapping : AuditedEntity
{
    public Guid EnvId { get; set; }
    public Guid FlagId { get; set; }
    public Guid MetricId { get; set; }

    public FlagMetricMapping()
    {
    }

    public FlagMetricMapping(Guid envId, Guid flagId, Guid metricId)
    {
        EnvId = envId;
        FlagId = flagId;
        MetricId = metricId;
    }
}
