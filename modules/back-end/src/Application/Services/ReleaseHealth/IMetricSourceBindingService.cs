#nullable enable

using Application.Bases.Models;
using Application.ReleaseHealth;
using Domain.ReleaseHealth;

namespace Application.Services.ReleaseHealth;

public interface IMetricSourceBindingService : IService<MetricSourceBinding>
{
    Task<Guid> GetCurrentMetricVersionIdAsync(Guid metricId);

    Task<MetricSourceBinding?> GetCurrentAsync(Guid envId, Guid metricVersionId);

    Task<Dictionary<Guid, int>> GetCurrentRevisionsAsync(Guid envId, Guid[] metricVersionIds);

    Task<PagedResult<MetricSourceBinding>> GetHistoryAsync(Guid envId, Guid metricId, MetricFilter filter);
}
