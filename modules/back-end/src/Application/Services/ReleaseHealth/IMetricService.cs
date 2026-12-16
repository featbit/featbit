using Domain.ReleaseHealth;

namespace Application.Services.ReleaseHealth;

public interface IMetricService : IService<Metric>
{
    /// <summary>
    /// Returns the metrics of a project, ordered by name.
    /// </summary>
    Task<ICollection<Metric>> GetListAsync(Guid projectId);

    /// <summary>
    /// Adds a metric with its first version, setting the version's metric id.
    /// Adds nothing and returns false if the metric's key is already used in its project.
    /// </summary>
    Task<bool> TryAddAsync(Metric metric, MetricVersion version);

    /// <summary>
    /// Adds a version to a metric. Adds nothing and returns false if the metric already has a version with that number,
    /// which happens when another update added it first.
    /// </summary>
    Task<bool> TryAddVersionAsync(MetricVersion version);

    /// <summary>
    /// Returns the versions of a metric, ordered by number, so the last one is the current version.
    /// </summary>
    Task<ICollection<MetricVersion>> GetVersionsAsync(Guid metricId);

    /// <summary>
    /// Returns the current version, the one with the highest number, of each metric.
    /// </summary>
    Task<ICollection<MetricVersion>> GetCurrentVersionsAsync(ICollection<Guid> metricIds);

    /// <summary>
    /// Deletes a metric and its versions.
    /// </summary>
    Task DeleteWithVersionsAsync(Guid id);
}
