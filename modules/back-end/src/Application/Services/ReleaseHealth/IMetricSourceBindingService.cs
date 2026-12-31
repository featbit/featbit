#nullable enable

using Application.Bases.Models;
using Application.ReleaseHealth;
using Domain.ReleaseHealth;

namespace Application.Services.ReleaseHealth;

public interface IMetricSourceBindingService : IService<MetricSourceBinding>
{
    /// <summary>
    /// Returns the current version of a metric. The metric must belong to the project of the environment.
    /// </summary>
    Task<Guid> GetCurrentMetricVersionIdAsync(Guid envId, Guid metricId);

    Task<MetricSourceBinding?> GetCurrentAsync(Guid envId, Guid metricVersionId);

    Task<Dictionary<Guid, int>> GetCurrentRevisionsAsync(Guid envId, Guid[] metricVersionIds);

    Task<PagedResult<MetricSourceBinding>> GetHistoryAsync(Guid envId, Guid metricId, MetricFilter filter);

    /// <summary>
    /// Returns the current binding of every version of the metrics, in every environment.
    /// </summary>
    Task<ICollection<MetricSourceBinding>> GetCurrentListAsync(Guid[] metricIds);

    /// <summary>
    /// Marks the binding as being queried. Returns false if it was queried after it was read, by another API server.
    /// </summary>
    Task<bool> TryStartQueryAsync(MetricSourceBinding binding, DateTime queriedAt);

    /// <summary>
    /// Saves whether the last query of the binding succeeded, without changing any other field.
    /// </summary>
    Task FinishQueryAsync(Guid id, string status);
}
