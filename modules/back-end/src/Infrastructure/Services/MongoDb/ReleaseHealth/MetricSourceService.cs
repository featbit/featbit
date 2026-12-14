using Application.Services.ReleaseHealth;
using Domain.ReleaseHealth;
using MongoDB.Driver;

namespace Infrastructure.Services.MongoDb.ReleaseHealth;

public class MetricSourceService(MongoDbClient mongoDb)
    : MongoDbService<MetricSource>(mongoDb), IMetricSourceService
{
    public async Task<ICollection<MetricSource>> GetListAsync(Guid envId)
    {
        return await Collection
            .Find(x => x.EnvId == envId)
            .SortBy(x => x.Name)
            .ToListAsync();
    }

    public async Task<bool> UpdateKeepingCredentialAsync(MetricSource metricSource)
    {
        var filter = Builders<MetricSource>.Filter.Where(
            x => x.Id == metricSource.Id && x.ProviderType == metricSource.ProviderType
        );
        var update = Builders<MetricSource>.Update
            .Set(x => x.Name, metricSource.Name)
            .Set(x => x.ProviderType, metricSource.ProviderType)
            .Set(x => x.Settings, metricSource.Settings)
            .Set(x => x.UpdatedAt, metricSource.UpdatedAt);

        var result = await Collection.UpdateOneAsync(filter, update);
        return result.MatchedCount > 0;
    }
}
