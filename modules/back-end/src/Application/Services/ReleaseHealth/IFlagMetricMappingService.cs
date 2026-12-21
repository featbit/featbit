using Domain.ReleaseHealth;

namespace Application.Services.ReleaseHealth;

public interface IFlagMetricMappingService : IService<FlagMetricMapping>
{
    /// <summary>
    /// Returns the mappings of a flag in its environment, newest first.
    /// </summary>
    Task<ICollection<FlagMetricMapping>> GetListAsync(Guid envId, Guid flagId);
}
