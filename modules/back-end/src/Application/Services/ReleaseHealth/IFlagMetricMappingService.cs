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
}
