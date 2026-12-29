using Application.Services.ReleaseHealth;
using Domain.ReleaseHealth;
using MongoDB.Driver;
using MongoDB.Driver.Linq;

namespace Infrastructure.Services.MongoDb.ReleaseHealth;

public class FlagMetricMappingService(MongoDbClient mongoDb)
    : MongoDbService<FlagMetricMapping>(mongoDb), IFlagMetricMappingService
{
    public async Task<ICollection<FlagMetricMapping>> GetListAsync(Guid envId, Guid flagId)
    {
        return await Queryable
            .Where(x => x.EnvId == envId && x.FlagId == flagId)
            .OrderByDescending(x => x.CreatedAt)
            .ThenBy(x => x.Id)
            .ToListAsync();
    }

    public async Task<ICollection<(Guid EnvId, Guid MetricId)>> GetMetricsInUseAsync()
    {
        var metrics = await Queryable
            .Select(x => new { x.EnvId, x.MetricId })
            .Distinct()
            .ToListAsync();

        return metrics.Select(x => (x.EnvId, x.MetricId)).ToList();
    }

    public async Task<bool> TrySaveResultsAsync(FlagMetricMapping mapping, DateTime queriedAt)
    {
        var result = await Collection.UpdateOneAsync(
            x => x.Id == mapping.Id && x.UpdatedAt == mapping.UpdatedAt &&
                 (x.QueriedAt == null || x.QueriedAt < queriedAt),
            Builders<FlagMetricMapping>.Update
                .Set(x => x.RuleResults, mapping.RuleResults)
                .Set(x => x.QueriedAt, queriedAt)
        );

        return result.ModifiedCount > 0;
    }
}
