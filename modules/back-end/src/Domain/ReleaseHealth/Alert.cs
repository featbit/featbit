namespace Domain.ReleaseHealth;

/// <summary>
/// One alert of a <see cref="GuardRule"/>, from its trigger to its recovery. A rule has at most one open alert. An alert
/// stays when its rule or mapping is removed, and it then never recovers.
/// </summary>
public class Alert : Entity
{
    public Guid EnvId { get; set; }

    public Guid FlagId { get; set; }

    public Guid MetricId { get; set; }

    public Guid RuleId { get; set; }

    public DateTime TriggeredAt { get; set; }

    /// <summary>
    /// Null while the alert is open.
    /// </summary>
    public DateTime? RecoveredAt { get; set; }

    /// <summary>
    /// What webhooks get when the alert is triggered: the flag, the metric, the rule and the check at that time.
    /// </summary>
    public WebhookAlert Trigger { get; set; }

    /// <summary>
    /// What webhooks get when the alert recovers. Null while the alert is open.
    /// </summary>
    public WebhookAlert Recovery { get; set; }

    public Alert()
    {
    }

    public Alert(FlagMetricMapping mapping, Guid ruleId, DateTime triggeredAt)
    {
        // the webhook data needs the id before the alert is saved
        Id = Guid.NewGuid();
        EnvId = mapping.EnvId;
        FlagId = mapping.FlagId;
        MetricId = mapping.MetricId;
        RuleId = ruleId;
        TriggeredAt = triggeredAt;
    }
}
