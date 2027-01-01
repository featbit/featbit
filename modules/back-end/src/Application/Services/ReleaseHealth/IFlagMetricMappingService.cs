using Domain.FeatureFlags;
using Domain.ReleaseHealth;

namespace Application.Services.ReleaseHealth;

public interface IFlagMetricMappingService : IService<FlagMetricMapping>
{
    /// <summary>
    /// Returns the mappings of a flag in its environment, newest first.
    /// </summary>
    Task<ICollection<FlagMetricMapping>> GetListAsync(Guid envId, Guid flagId);

    /// <summary>
    /// Returns every environment and metric that at least one flag uses, each pair once.
    /// </summary>
    Task<ICollection<(Guid EnvId, Guid MetricId)>> GetMetricsInUseAsync();

    /// <summary>
    /// Saves the latest result of each rule. Saves nothing and returns false if the rules were edited after the mapping
    /// was read, or if results from the same query or a newer one are already saved. <paramref name="queriedAt"/> is
    /// when the query started.
    /// </summary>
    Task<bool> TrySaveResultsAsync(FlagMetricMapping mapping, DateTime queriedAt);

    /// <summary>
    /// Returns what an audit log keeps of a mapping. Its metric and webhooks may no longer exist.
    /// </summary>
    Task<MappingAuditSnapshot> GetAuditSnapshotAsync(FlagMetricMapping mapping, FeatureFlag flag);
}
