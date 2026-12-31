using Domain.ReleaseHealth;

namespace Application.ReleaseHealth;

public class MetricMappingVm
{
    public Guid Id { get; set; }
    public Guid EnvId { get; set; }
    public Guid FlagId { get; set; }
    public Guid MetricId { get; set; }

    /// <summary>
    /// The alert rules. Empty if the flag only shows the metric.
    /// </summary>
    public List<GuardRule> Rules { get; set; }

    /// <summary>
    /// The latest result of each rule, by rule id. A rule that was not checked since the rules were last saved has
    /// none.
    /// </summary>
    public List<RuleResult> RuleResults { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    public MetricMappingVm()
    {
    }

    public MetricMappingVm(FlagMetricMapping mapping)
    {
        Id = mapping.Id;
        EnvId = mapping.EnvId;
        FlagId = mapping.FlagId;
        MetricId = mapping.MetricId;
        Rules = mapping.Rules;
        RuleResults = mapping.RuleResults;
        CreatedAt = mapping.CreatedAt;
        UpdatedAt = mapping.UpdatedAt;
    }
}
