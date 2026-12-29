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

    /// <summary>
    /// The alert rules of a Guard mapping. Empty for a Trend mapping, which only shows the metric.
    /// </summary>
    public List<GuardRule> Rules { get; set; } = [];

    /// <summary>
    /// The latest result of each rule. A rule that was not checked since the rules were last saved has none.
    /// </summary>
    public List<RuleResult> RuleResults { get; set; } = [];

    /// <summary>
    /// When the metric query started that the rule results come from. Results of an earlier query are outdated.
    /// </summary>
    public DateTime? QueriedAt { get; set; }

    public FlagMetricMapping()
    {
    }

    public FlagMetricMapping(Guid envId, Guid flagId, Guid metricId, List<GuardRule> rules)
    {
        EnvId = envId;
        FlagId = flagId;
        MetricId = metricId;
        SetRules(rules);
    }

    /// <summary>
    /// Replaces the full list of rules. A rule sent with its current id is the same rule, edited. Any other rule is new
    /// and gets a new id.
    /// </summary>
    public void UpdateRules(List<GuardRule> rules)
    {
        SetRules(rules);
        RuleResults = [];
        UpdatedAt = DateTime.UtcNow;
    }

    private void SetRules(List<GuardRule> rules)
    {
        var ids = Rules.Select(x => x.Id).ToHashSet();
        foreach (var rule in rules)
        {
            // each id is used once, so a repeated id gets a new one too
            if (!ids.Remove(rule.Id))
            {
                rule.Id = Guid.NewGuid();
            }
        }

        Rules = rules;
    }
}
