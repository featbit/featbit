using Application.Services.ReleaseHealth;
using Domain.ReleaseHealth;
using MongoDB.Driver;
using MongoDB.Driver.Linq;

namespace Infrastructure.Services.MongoDb.ReleaseHealth;

public class MetricSnapshotService(MongoDbClient mongoDb)
    : MongoDbService<MetricSnapshot>(mongoDb), IMetricSnapshotService
{
    public async Task<DateTime?> GetLastSucceededAtAsync(Guid bindingId, DateTime since)
    {
        return await Queryable
            .Where(x => x.BindingId == bindingId && x.Status == QueryStatuses.Succeeded && x.QueriedAt >= since)
            .OrderByDescending(x => x.QueriedAt)
            .Select(x => (DateTime?)x.QueriedAt)
            .FirstOrDefaultAsync();
    }

    public async Task DeleteBeforeAsync(DateTime queriedAt)
    {
        await Collection.DeleteManyAsync(x => x.QueriedAt < queriedAt);
    }
}
