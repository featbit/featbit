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
    /// Saves the latest rule results and when their query started, without changing any other field. Returns false and
    /// saves nothing if the rules were saved after the mapping was read, or if there are results of the same or a later
    /// query.
    /// </summary>
    Task<bool> TrySaveResultsAsync(FlagMetricMapping mapping, DateTime queriedAt);
}
