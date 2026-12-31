using Application.Bases.Exceptions;
using Application.Bases.Models;
using Application.ReleaseHealth;
using Application.Services.ReleaseHealth;
using Domain.ReleaseHealth;
using MongoDB.Driver;
using MongoDB.Driver.Linq;
using Environment = Domain.Environments.Environment;

namespace Infrastructure.Services.MongoDb.ReleaseHealth;

public class MetricSourceBindingService(MongoDbClient mongoDb)
    : MongoDbService<MetricSourceBinding>(mongoDb), IMetricSourceBindingService
{
    public async Task<Guid> GetCurrentMetricVersionIdAsync(Guid envId, Guid metricId)
    {
        var projectId = await MongoDb.QueryableOf<Environment>()
            .Where(x => x.Id == envId)
            .Select(x => x.ProjectId)
            .FirstOrDefaultAsync();

        return await MongoDb.CollectionOf<Metric>()
            .Find(x => x.Id == metricId && x.ProjectId == projectId)
            .Project(x => (Guid?)x.CurrentVersionId)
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

    public async Task<ICollection<MetricSourceBinding>> GetCurrentListAsync(Guid[] metricIds)
    {
        return await Queryable
            .Where(x => metricIds.Contains(x.MetricId))
            // the order of the index, so that MongoDB doesn't sort in memory
            .OrderBy(x => x.EnvId)
            .ThenBy(x => x.MetricVersionId)
            .ThenByDescending(x => x.Revision)
            .GroupBy(x => new { x.EnvId, x.MetricVersionId })
            .Select(g => g.First())
            .ToListAsync();
    }

    public async Task<bool> TryStartQueryAsync(MetricSourceBinding binding, DateTime queriedAt)
    {
        var filter = Builders<MetricSourceBinding>.Filter.Where(
            x => x.Id == binding.Id && x.LastQueriedAt == binding.LastQueriedAt
        );
        var update = Builders<MetricSourceBinding>.Update
            .Set(x => x.QueryStatus, QueryStatuses.Querying)
            .Set(x => x.LastQueriedAt, queriedAt);

        var result = await Collection.UpdateOneAsync(filter, update);
        return result.MatchedCount > 0;
    }

    public async Task FinishQueryAsync(Guid id, string status)
    {
        await Collection.UpdateOneAsync(
            x => x.Id == id, Builders<MetricSourceBinding>.Update.Set(x => x.QueryStatus, status)
        );
    }
}
