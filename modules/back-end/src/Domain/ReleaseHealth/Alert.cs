namespace Domain.ReleaseHealth;

/// <summary>
/// An alert of a <see cref="GuardRule"/>. A rule can have only one open alert at a time. If the rule or its mapping is
/// removed while the alert is open, the alert is kept and stays open.
/// </summary>
public class Alert : Entity
{
    public Guid EnvId { get; set; }

    public Guid FlagId { get; set; }

    public Guid MetricId { get; set; }

    public Guid RuleId { get; set; }

    public DateTime TriggeredAt { get; set; }

    /// <summary>
    /// When the alert closed. Null while it is open.
    /// </summary>
    public DateTime? RecoveredAt { get; set; }

    /// <summary>
    /// The data for the "alert.triggered" webhook: the flag, metric, rule and check result when the alert opened.
    /// </summary>
    public WebhookAlert Trigger { get; set; }

    /// <summary>
    /// The data for the "alert.recovered" webhook. Null while the alert is open.
    /// </summary>
    public WebhookAlert Recovery { get; set; }

    public Alert()
    {
    }

    public Alert(FlagMetricMapping mapping, Guid ruleId, DateTime triggeredAt)
    {
        // Create the id here, because the webhook data contains it and is built before the alert is saved.
        Id = Guid.NewGuid();
        EnvId = mapping.EnvId;
        FlagId = mapping.FlagId;
        MetricId = mapping.MetricId;
        RuleId = ruleId;
        TriggeredAt = triggeredAt;
    }
}
