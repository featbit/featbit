using Domain.ReleaseHealth;

namespace Application.Services.ReleaseHealth;

public interface IMetricSourceService : IService<MetricSource>
{
    /// <summary>
    /// Returns the metric sources of an environment, ordered by name.
    /// </summary>
    Task<ICollection<MetricSource>> GetListAsync(Guid envId);

    /// <summary>
    /// Saves every field of the metric source except its credential, so an update that keeps the credential
    /// can't overwrite one that a concurrent update saved after this one read it.
    /// Saves nothing and returns false if the stored provider type is no longer the metric source's, because the
    /// stored credential may then belong to another provider.
    /// </summary>
    Task<bool> UpdateKeepingCredentialAsync(MetricSource metricSource);
}
