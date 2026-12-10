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
}
