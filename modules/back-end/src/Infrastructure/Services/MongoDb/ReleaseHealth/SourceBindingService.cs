using Application.Services.ReleaseHealth;
using Domain.ReleaseHealth;
using MongoDB.Driver;

namespace Infrastructure.Services.MongoDb.ReleaseHealth;

public class SourceBindingService(MongoDbClient mongoDb)
    : MongoDbService<SourceBinding>(mongoDb), ISourceBindingService
{
    public async Task<SourceBinding> GetCurrentAsync(Guid envId, Guid metricVersionId)
    {
        return await Collection
            .Find(x => x.EnvId == envId && x.MetricVersionId == metricVersionId)
            .SortByDescending(x => x.Revision)
            .FirstOrDefaultAsync();
    }

    public async Task<bool> TryAddAsync(SourceBinding binding)
    {
        try
        {
            await Collection.InsertOneAsync(binding);
            return true;
        }
        catch (MongoWriteException ex) when (ex.WriteError.Category == ServerErrorCategory.DuplicateKey)
        {
            return false;
        }
    }
}
