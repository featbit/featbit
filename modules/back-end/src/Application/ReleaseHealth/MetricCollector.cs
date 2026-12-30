using Application.Bases;
using Application.Bases.Exceptions;
using Application.Services.ReleaseHealth;
using Domain.ReleaseHealth;

namespace Application.ReleaseHealth;

/// <summary>
/// A metric to collect in an environment, shared by every flag that uses it there.
/// </summary>
/// <param name="Binding">The current binding of the metric version the environment uses.</param>
/// <param name="Metric">The metric.</param>
/// <param name="Version">The metric version the environment uses. Every value must fit its result contract.</param>
/// <param name="ResumedAt">When the metric was last resumed. Earlier points are not kept.</param>
public record DueMetric(MetricSourceBinding Binding, Metric Metric, MetricVersion Version, DateTime ResumedAt);

/// <summary>
/// Finds the metrics that are due and queries them. Saves the result of each query as a <see cref="MetricSnapshot"/>,
/// then checks the alert rules that use the metric.
/// </summary>
public class MetricCollector(
    IFlagMetricMappingService mappings,
    IMetricMonitorService monitors,
    IMetricService metrics,
    IMetricSourceBindingService bindings,
    IMetricSourceService sources,
    IMetricSnapshotService snapshots,
    ICredentialProtector protector,
    IEnumerable<IConnectionTester> testers,
    RuleChecker ruleChecker)
{
    /// <summary>
    /// Returns the metrics to query now. A metric is collected in an environment when a flag uses it there, the
    /// environment has a binding for it and someone has resumed it.
    /// </summary>
    public async Task<List<DueMetric>> GetDueAsync(DateTime now)
    {
        var metricsInUse = await mappings.GetMetricsInUseAsync();
        if (metricsInUse.Count == 0)
        {
            return [];
        }

        var metricIds = metricsInUse.Select(x => x.MetricId).Distinct().ToArray();
        var metricsById = (await metrics.FindManyAsync(x => metricIds.Contains(x.Id))).ToDictionary(x => x.Id);
        var monitorsByMetric = (await monitors.FindManyAsync(x => metricIds.Contains(x.MetricId)))
            .ToDictionary(x => (x.EnvId, x.MetricId));
        var bindingsByMetric = (await bindings.GetCurrentListAsync(metricIds)).ToLookup(x => (x.EnvId, x.MetricId));

        var due = new List<DueMetric>();
        foreach (var key in metricsInUse)
        {
            var monitor = monitorsByMetric.GetValueOrDefault(key);
            if (monitor is null or { IsPaused: true } || !metricsById.TryGetValue(key.MetricId, out var metric))
            {
                continue;
            }

            var candidates = bindingsByMetric[key].ToDictionary(x => x.MetricVersionId);
            var version = metric.GetVersionInUse(candidates.Keys);
            if (version != null && candidates[version.Id].IsDue(now))
            {
                due.Add(new DueMetric(candidates[version.Id], metric, version, monitor.UpdatedAt));
            }
        }

        return due;
    }

    /// <summary>
    /// Queries the metric source, saves the result and checks the alert rules, unless another API server has started
    /// the same query or the metric source was deleted.
    /// </summary>
    public async Task CollectAsync(DueMetric due, CancellationToken cancellationToken)
    {
        var binding = due.Binding;
        var source = await sources.FindOneAsync(x => x.Id == binding.MetricSourceId);
        if (source == null)
        {
            return;
        }

        var now = DateTime.UtcNow;
        if (!await bindings.TryStartQueryAsync(binding, now))
        {
            return;
        }

        var earliest = now - MetricSourceBinding.MaxLookback;
        var start = binding.GetQueryStart(now, await snapshots.GetLastSucceededAtAsync(binding.Id, earliest));
        var result = await QueryAsync(source, binding.QueryConfiguration, start, now, cancellationToken);
        if (result.Success)
        {
            // NaN means there is no value at that time, such as an error rate while there are no requests
            var points = result.Points
                .Where(x => !double.IsNaN(x.Value) && x.Timestamp >= due.ResumedAt)
                .ToList();
            result = PreviewResult.Ok(points).CheckAgainst(due.Version.ResultContract);
        }

        var snapshot = new MetricSnapshot(binding.Id, now, result.Reason, result.Points);
        await snapshots.AddOneAsync(snapshot);
        await bindings.FinishQueryAsync(binding.Id, snapshot.Status);
        await ruleChecker.CheckAsync(due, now);
    }

    private async Task<PreviewResult> QueryAsync(
        MetricSource source,
        QueryConfiguration query,
        DateTime start,
        DateTime end,
        CancellationToken cancellationToken)
    {
        // the source can have been changed to another provider after the binding was saved
        if (!query.MatchesProvider(source.ProviderType))
        {
            return PreviewResult.Failed(ErrorCodes.QueryProviderMismatch);
        }

        MetricSourceCredential credential;
        try
        {
            credential = source.Credential == null ? null : protector.Unprotect(source.EnvId, source.Credential);
        }
        catch (BusinessException ex)
        {
            // the message is an error code: the credential key is missing, or doesn't fit the credential
            return PreviewResult.Failed(ex.Message);
        }

        var tester = testers.Single(x => x.ProviderType == source.ProviderType);
        return await tester.PreviewAsync(source.Settings, credential, query, start, end, cancellationToken);
    }
}
