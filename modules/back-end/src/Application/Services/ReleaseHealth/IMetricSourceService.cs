using Domain.ReleaseHealth;

namespace Application.Services.ReleaseHealth;

public interface IMetricSourceService : IService<MetricSource>
{
    /// <summary>
    /// Returns the metric sources of an environment, ordered by name.
    /// </summary>
    Task<ICollection<MetricSource>> GetListAsync(Guid envId);
}
