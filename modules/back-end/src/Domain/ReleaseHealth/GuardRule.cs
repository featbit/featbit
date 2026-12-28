namespace Domain.ReleaseHealth;

/// <summary>
/// An alert rule of a <see cref="FlagMetricMapping"/>, stored inside the mapping. Each rule is checked on its own and has
/// its own alerts.
/// </summary>
public class GuardRule
{
    /// <summary>
    /// Made by the server. Send it back to keep the rule. A rule without the id of one of the mapping's rules is new.
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// The display name of the rule, at most 80 characters.
    /// </summary>
    public string Name { get; set; }

    /// <summary>
    /// The level of the rule's alerts: "warning" or "critical".
    /// </summary>
    public string Severity { get; set; }

    /// <summary>
    /// ">", ">=", "&lt;" or "&lt;=".
    /// </summary>
    public string Operator { get; set; }

    /// <summary>
    /// In the unit of the metric version the environment uses. Null only in a request that leaves it out, which is
    /// invalid.
    /// </summary>
    public double? Threshold { get; set; }

    /// <summary>
    /// "latest", "average", "minimum" or "maximum".
    /// </summary>
    public string Reducer { get; set; }

    /// <summary>
    /// The length of the window, from 1 to 60.
    /// </summary>
    public int LookbackMinutes { get; set; }

    /// <summary>
    /// How long the rule must be breached before an alert is triggered, from 0 to 60.
    /// </summary>
    public int SustainMinutes { get; set; }

    /// <summary>
    /// How long the rule must not be breached before its alert recovers, from 0 to 60.
    /// </summary>
    public int RecoveryMinutes { get; set; }

    /// <summary>
    /// How old a point must be to count, from 0 to 60, for sources whose latest points can still change.
    /// </summary>
    public int DataDelayMinutes { get; set; }

    /// <summary>
    /// The webhook that receives the rule's alerts.
    /// </summary>
    public Guid WebhookId { get; set; }

    public bool IsValid()
    {
        return !string.IsNullOrWhiteSpace(Name) && Name.Length <= 80 &&
               RuleSeverities.IsDefined(Severity) &&
               RuleOperators.IsDefined(Operator) &&
               Threshold.HasValue && double.IsFinite(Threshold.Value) &&
               RuleReducers.IsDefined(Reducer) &&
               LookbackMinutes is >= 1 and <= 60 &&
               SustainMinutes is >= 0 and <= 60 &&
               RecoveryMinutes is >= 0 and <= 60 &&
               DataDelayMinutes is >= 0 and <= 60 &&
               WebhookId != Guid.Empty;
    }
}
