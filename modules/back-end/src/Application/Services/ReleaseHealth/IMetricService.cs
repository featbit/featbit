using Application.Bases.Models;
using Application.ReleaseHealth;
using Domain.ReleaseHealth;

namespace Application.Services.ReleaseHealth;

public interface IMetricService : IService<Metric>
{
    /// <summary>
    /// Returns a page of the metrics of a project, ordered by name.
    /// </summary>
    Task<PagedResult<Metric>> GetListAsync(Guid projectId, MetricFilter filter);
}
