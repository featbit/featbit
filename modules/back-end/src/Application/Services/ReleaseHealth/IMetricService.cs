using Application.Bases.Models;
using Application.ReleaseHealth;
using Domain.ReleaseHealth;

namespace Application.Services.ReleaseHealth;

public interface IMetricService : IService<Metric>
{
    Task<Metric> GetAsync(Guid projectId, Guid id);

    /// <summary>
    /// Returns a page of the metrics of a project, newest first.
    /// </summary>
    Task<PagedResult<Metric>> GetListAsync(Guid projectId, MetricFilter filter);
}
