using Application.Bases.Exceptions;
using Application.Bases.Models;
using Application.ReleaseHealth;
using Application.Services.ReleaseHealth;
using Domain.ReleaseHealth;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Services.EntityFrameworkCore.ReleaseHealth;

public class MetricSourceBindingService(AppDbContext dbContext)
    : EntityFrameworkCoreService<MetricSourceBinding>(dbContext), IMetricSourceBindingService
{
    public async Task<Guid> GetCurrentMetricVersionIdAsync(Guid metricId)
    {
        return await QueryableOf<Metric>()
            .Where(x => x.Id == metricId)
            .Select(x => (Guid?)x.CurrentVersionId)
            .FirstOrDefaultAsync()
            ?? throw new EntityNotFoundException(nameof(Metric), metricId.ToString());
    }

    public async Task<MetricSourceBinding?> GetCurrentAsync(Guid envId, Guid metricVersionId)
    {
        return await Queryable
            .Where(x => x.EnvId == envId && x.MetricVersionId == metricVersionId)
            .OrderByDescending(x => x.Revision)
            .FirstOrDefaultAsync();
    }

    public async Task<Dictionary<Guid, int>> GetCurrentRevisionsAsync(Guid envId, Guid[] metricVersionIds)
    {
        var revisions = await Queryable
            .Where(x => x.EnvId == envId && metricVersionIds.Contains(x.MetricVersionId))
            .GroupBy(x => x.MetricVersionId)
            .Select(g => new { MetricVersionId = g.Key, Revision = g.Max(x => x.Revision) })
            .ToListAsync();

        return revisions.ToDictionary(x => x.MetricVersionId, x => x.Revision);
    }

    public async Task<PagedResult<MetricSourceBinding>> GetHistoryAsync(Guid envId, Guid metricId, MetricFilter filter)
    {
        var query = Queryable.Where(x => x.EnvId == envId && x.MetricId == metricId);

        var totalCount = await query.CountAsync();
        var items = await query
            .OrderByDescending(x => x.CreatedAt)
            .ThenBy(x => x.Id)
            .Skip(filter.PageIndex * filter.PageSize)
            .Take(filter.PageSize)
            .ToListAsync();

        return new PagedResult<MetricSourceBinding>(totalCount, items);
    }
}
