using Domain.ReleaseHealth;

namespace Application.Services.ReleaseHealth;

public interface IMetricSourceService : IService<MetricSource>
{
    Task<MetricSource> GetAsync(Guid envId, Guid id);

    /// <summary>
    /// Returns the metric sources of an environment, ordered by name.
    /// </summary>
    Task<ICollection<MetricSource>> GetListAsync(Guid envId);

    /// <summary>
    /// Saves every field of the metric source except its credential.
    /// Saves nothing and returns false if the stored credential is no longer the metric source's, because the
    /// stored one may then belong to another provider or endpoint.
    /// </summary>
    Task<bool> UpdateKeepingCredentialAsync(MetricSource metricSource);
}
