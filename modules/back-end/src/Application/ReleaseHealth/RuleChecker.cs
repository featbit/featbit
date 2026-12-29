using Application.Services.ReleaseHealth;
using Domain.ReleaseHealth;

namespace Application.ReleaseHealth;

/// <summary>
/// Checks the alert rules of every flag that uses a metric in an environment, and saves the latest result of each rule.
/// </summary>
public class RuleChecker(IFlagMetricMappingService mappings, IMetricSnapshotService snapshots)
{
    /// <summary>
    /// Call it after a query of the metric was saved, on the API server that ran the query, so each query is checked
    /// once.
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

        // the newest point of a window can be one lookback old, and the window goes back another lookback from there
        var minutes = guards.SelectMany(x => x.Rules).Max(x => x.DataDelayMinutes + 2 * x.LookbackMinutes);
        var from = queriedAt.AddMinutes(-minutes);
        var recent = await snapshots.FindManyAsync(x => x.BindingId == binding.Id && x.QueriedAt >= from);

        // a slow query can end after a later one that another API server ran
        var latest = recent.MaxBy(x => x.QueriedAt)!;
        var points = MetricSnapshot.MergePoints(recent, from, latest.QueriedAt);

        foreach (var mapping in guards)
        {
            mapping.RuleResults = mapping.Rules
                .Select(x => latest.FailureReason != null
                    ? new RuleResult(x.Id, latest.FailureReason)
                    : x.Check(points, latest.QueriedAt, due.ResultContract, due.ResumedAt))
                .ToList();

            await mappings.SaveResultsAsync(mapping);
        }
    }
}
