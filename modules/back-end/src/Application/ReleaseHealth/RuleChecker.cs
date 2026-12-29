using Application.Services.ReleaseHealth;
using Domain.Environments;
using Domain.FeatureFlags;
using Domain.ReleaseHealth;

namespace Application.ReleaseHealth;

/// <summary>
/// Checks the alert rules that use a metric, and opens or closes their alerts. It runs after each metric query, on the
/// API server that ran the query.
/// </summary>
public class RuleChecker(
    IFlagMetricMappingService mappings,
    IMetricSnapshotService snapshots,
    IMetricMonitorService monitors,
    IMetricSourceBindingService bindings,
    IAlertService alerts,
    IFeatureFlagService flags,
    IWebhookHandler webhookHandler)
{
    /// <summary>
    /// Checks all rules that use this metric in this environment, and saves the latest result of each rule.
    /// </summary>
    public async Task CheckAsync(DueMetric due, DateTime queriedAt)
    {
        var binding = due.Binding;
        var guards = (await mappings.FindManyAsync(x => x.EnvId == binding.EnvId && x.MetricId == binding.MetricId))
            .Where(x => x.Rules.Count > 0)
            .ToList();
        if (guards.Count == 0)
        {
            return;
        }

        // How far back we need data. We add three lookbacks to the sustain or recovery time, because the newest point
        // can be one lookback old, a gap in the data can be one lookback long, and so is the first window.
        var minutes = guards
            .SelectMany(x => x.Rules)
            .Max(x => x.DataDelayMinutes + 3 * x.LookbackMinutes + Math.Max(x.SustainMinutes, x.RecoveryMinutes));
        var from = queriedAt.AddMinutes(-minutes);
        var recent = await snapshots.FindManyAsync(x => x.BindingId == binding.Id && x.QueriedAt >= from);

        // Another API server may have finished a newer query while this one was running, so use the newest one.
        var latest = recent.MaxBy(x => x.QueriedAt)!;
        var points = MetricSnapshot.MergePoints(recent, from, latest.QueriedAt);

        var ruleIds = guards.SelectMany(x => x.Rules).Select(x => x.Id).ToArray();
        var openAlerts = (await alerts.FindManyAsync(x => ruleIds.Contains(x.RuleId) && x.RecoveredAt == null))
            .ToDictionary(x => x.RuleId);

        if (!await IsCurrentAsync(due))
        {
            return;
        }

        foreach (var mapping in guards)
        {
            var changed = new List<(GuardRule Rule, RuleResult Result)>();
            mapping.RuleResults = [];
            foreach (var rule in mapping.Rules)
            {
                var result = latest.FailureReason != null
                    ? new RuleResult(rule.Id, latest.FailureReason)
                    : rule.Check(points, latest.QueriedAt, due.Version.ResultContract, due.ResumedAt);
                mapping.RuleResults.Add(result);

                if (result.IsBreached is not { } isBreached)
                {
                    continue;
                }

                var isOpen = openAlerts.ContainsKey(rule.Id);
                if (isBreached != isOpen && rule.HasLasted(result, points, due.ResumedAt))
                {
                    isOpen = isBreached;
                    changed.Add((rule, result));
                }

                result.HealthStatus = isOpen ? rule.Severity : RuleResult.Healthy;
            }

            // Saving fails if a newer query was already checked or the rules were edited. Then don't change any alert.
            if (await mappings.TrySaveResultsAsync(mapping, latest.QueriedAt) && changed.Count > 0)
            {
                await ChangeAlertsAsync(due, mapping, changed, openAlerts);
            }
        }
    }

    /// <summary>
    /// Returns false if the metric was paused, resumed or given a new query after this query started.
    /// </summary>
    private async Task<bool> IsCurrentAsync(DueMetric due)
    {
        var binding = due.Binding;

        return await monitors.AnyAsync(x =>
                   x.EnvId == binding.EnvId && x.MetricId == binding.MetricId &&
                   !x.IsPaused && x.UpdatedAt == due.ResumedAt) &&
               !await bindings.AnyAsync(x =>
                   x.EnvId == binding.EnvId && x.MetricId == binding.MetricId && x.CreatedAt > binding.CreatedAt);
    }

    private async Task ChangeAlertsAsync(
        DueMetric due,
        FlagMetricMapping mapping,
        List<(GuardRule Rule, RuleResult Result)> changed,
        Dictionary<Guid, Alert> openAlerts)
    {
        var flag = await flags.FindOneAsync(x => x.Id == mapping.FlagId);
        if (flag == null)
        {
            // The flag was deleted but its mapping still exists. Don't open or close alerts for it.
            return;
        }

        foreach (var (rule, result) in changed)
        {
            if (openAlerts.TryGetValue(rule.Id, out var alert))
            {
                alert.RecoveredAt = result.CheckedAt;
                alert.Recovery = Describe(alert, due, mapping, flag, rule, result);
                if (!await alerts.TryRecoverAsync(alert))
                {
                    continue;
                }
            }
            else
            {
                alert = new Alert(mapping, rule.Id, result.CheckedAt);
                alert.Trigger = Describe(alert, due, mapping, flag, rule, result);

                // A unique index allows only one open alert per rule, so this fails if the rule already has one.
                await alerts.AddOneAsync(alert);
            }

            // Don't wait for the webhook to respond, so a slow webhook can't delay the other alerts.
            _ = webhookHandler.HandleAsync(alert.EnvId, alert.Recovery ?? alert.Trigger, rule.WebhookId);
        }
    }

    private static WebhookAlert Describe(
        Alert alert, DueMetric due, FlagMetricMapping mapping, FeatureFlag flag, GuardRule rule, RuleResult result)
    {
        var (binding, metric, version, _) = due;

        return new WebhookAlert(
            alert.Id,
            alert.TriggeredAt,
            alert.RecoveredAt,
            mapping.Id,
            new IdNameKeyProps { Id = flag.Id, Name = flag.Name, Key = flag.Key },
            new AlertMetric(
                metric.Id, metric.Key, metric.Name, version.Id, version.Version, version.ResultSemantics,
                metric.FractionDigits, version.ResultContract),
            new AlertSourceBinding(binding.Id, binding.Revision, binding.MetricSourceId),
            new AlertRule(
                rule.Id, rule.Name, rule.Severity,
                new AlertCondition(
                    rule.Operator, rule.Threshold!.Value, rule.Reducer, rule.LookbackMinutes, rule.SustainMinutes,
                    rule.RecoveryMinutes, rule.DataDelayMinutes)),
            new AlertEvaluation(
                result.CheckedAt, result.WindowStart!.Value, result.WindowEnd!.Value, result.PointCount!.Value,
                result.WindowEnd.Value, result.Value!.Value, result.HealthStatus),
            EvidenceUrl: null);
    }
}
