using Domain.Environments;
using Domain.FeatureFlags;
using Domain.ReleaseHealth;

namespace Application.ReleaseHealth;

/// <summary>
/// Creates the data that a webhook receives when an alert opens or closes.
/// </summary>
public static class WebhookAlertFactory
{
    public static WebhookAlert Create(
        Alert alert, DueMetric due, FlagMetricMapping mapping, FeatureFlag flag, GuardRule rule, RuleResult result)
    {
        var (binding, metric, version, _) = due;

        return new WebhookAlert(
            alert.Id, alert.TriggeredAt, alert.RecoveredAt, mapping.Id,
            new IdNameKeyProps { Id = flag.Id, Name = flag.Name, Key = flag.Key },
            new AlertMetric(
                metric.Id, metric.Key, metric.Name, version.Id, version.Version, version.ResultSemantics,
                metric.FractionDigits, version.ResultContract),
            new AlertSourceBinding(binding.Id, binding.Revision, binding.MetricSourceId),
            new AlertRule(rule.Id, rule.Name, rule.Severity, new AlertCondition(
                rule.Operator, rule.Threshold!.Value, rule.Reducer, rule.LookbackMinutes, rule.SustainMinutes,
                rule.RecoveryMinutes, rule.DataDelayMinutes)),
            new AlertEvaluation(
                result.CheckedAt, result.WindowStart!.Value, result.WindowEnd!.Value, result.PointCount!.Value,
                result.WindowEnd.Value, result.Value!.Value, result.HealthStatus),
            EvidenceUrl: null);
    }
}
