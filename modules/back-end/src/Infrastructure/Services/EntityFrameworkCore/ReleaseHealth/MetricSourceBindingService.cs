using Application.Bases.Exceptions;
using Application.Bases.Models;
using Application.ReleaseHealth;
using Application.Services.ReleaseHealth;
using Domain.ReleaseHealth;
using Microsoft.EntityFrameworkCore;
using Environment = Domain.Environments.Environment;

namespace Infrastructure.Services.EntityFrameworkCore.ReleaseHealth;

public class MetricSourceBindingService(AppDbContext dbContext)
    : EntityFrameworkCoreService<MetricSourceBinding>(dbContext), IMetricSourceBindingService
{
    public async Task<Guid> GetCurrentMetricVersionIdAsync(Guid envId, Guid metricId)
    {
        var query =
            from metric in QueryableOf<Metric>()
            join env in QueryableOf<Environment>() on metric.ProjectId equals env.ProjectId
            where metric.Id == metricId && env.Id == envId
            select (Guid?)metric.CurrentVersionId;

        return await query.FirstOrDefaultAsync()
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

    public async Task<ICollection<MetricSourceBinding>> GetCurrentListAsync(Guid[] metricIds)
    {
        return await Queryable
            .Where(x => metricIds.Contains(x.MetricId))
            .GroupBy(x => new { x.EnvId, x.MetricVersionId })
            .Select(g => g.OrderByDescending(x => x.Revision).First())
            .ToListAsync();
    }

    public async Task<bool> TryStartQueryAsync(MetricSourceBinding binding, DateTime queriedAt)
    {
        var updated = await Queryable
            .Where(x => x.Id == binding.Id && x.LastQueriedAt == binding.LastQueriedAt)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(x => x.QueryStatus, QueryStatuses.Querying)
                .SetProperty(x => x.LastQueriedAt, queriedAt)
            );

        return updated > 0;
    }

    public async Task FinishQueryAsync(Guid id, string status)
    {
        await Queryable
            .Where(x => x.Id == id)
            .ExecuteUpdateAsync(setters => setters.SetProperty(x => x.QueryStatus, status));
    }
}
