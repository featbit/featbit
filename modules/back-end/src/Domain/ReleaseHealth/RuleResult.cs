namespace Domain.ReleaseHealth;

/// <summary>
/// The latest check of a <see cref="GuardRule"/>. When the rule could not be checked, only the reason is set.
/// </summary>
public class RuleResult
{
    public const string Healthy = "healthy";

    public Guid RuleId { get; set; }

    public DateTime CheckedAt { get; set; }

    /// <summary>
    /// Why the rule could not be checked: one of <see cref="CheckReasons"/>, or the failure reason of the latest query.
    /// Null when it was checked.
    /// </summary>
    public string Reason { get; set; }

    /// <summary>
    /// The value of the window, which was compared with the threshold.
    /// </summary>
    public double? Value { get; set; }

    /// <summary>
    /// Whether this one window breached the threshold. It doesn't mean that there is an alert.
    /// </summary>
    public bool? IsBreached { get; set; }

    /// <summary>
    /// The severity of the rule while it has an open alert, otherwise "healthy". Null when the rule could not be checked.
    /// </summary>
    public string HealthStatus { get; set; }

    public DateTime? WindowStart { get; set; }

    /// <summary>
    /// The time of the newest point in the window.
    /// </summary>
    public DateTime? WindowEnd { get; set; }

    public int? PointCount { get; set; }

    public RuleResult()
    {
    }

    public RuleResult(Guid ruleId, string reason)
    {
        RuleId = ruleId;
        // MongoDB keeps milliseconds. The trigger and the recovery of an alert must send the same trigger time.
        CheckedAt = DateTimeOffset.FromUnixTimeMilliseconds(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()).UtcDateTime;
        Reason = reason;
    }
}
