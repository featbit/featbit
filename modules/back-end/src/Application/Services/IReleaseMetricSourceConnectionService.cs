using Domain.ReleaseMetricSourceConnections;

namespace Application.Services;

public interface IReleaseMetricSourceConnectionService : IService<ReleaseMetricSourceConnection>
{
    /// <summary>
    /// Returns the connections of an environment that have not been deleted, ordered by name.
    /// </summary>
    Task<ICollection<ReleaseMetricSourceConnection>> GetListAsync(Guid envId);

    /// <summary>
    /// Returns a connection of an environment that has not been deleted, or throws an EntityNotFoundException.
    /// </summary>
    Task<ReleaseMetricSourceConnection> GetAsync(Guid envId, Guid id);
}
