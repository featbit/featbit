using Application.Services.ReleaseHealth;
using Domain.ReleaseHealth;
using MongoDB.Driver;

namespace Infrastructure.Services.MongoDb.ReleaseHealth;

public class MetricService(MongoDbClient mongoDb)
    : MongoDbService<Metric>(mongoDb), IMetricService
{
    private IMongoCollection<MetricVersion> Versions => MongoDb.CollectionOf<MetricVersion>();

    public async Task<ICollection<Metric>> GetListAsync(Guid projectId)
    {
        return await Collection
            .Find(x => x.ProjectId == projectId)
            .SortBy(x => x.Name)
            .ToListAsync();
    }

    public async Task<bool> TryAddAsync(Metric metric, MetricVersion version)
    {
        if (!await TryInsertAsync(Collection, metric))
        {
            return false;
        }

        // without a transaction, remove the metric again if its first version can't be added
        try
        {
            version.MetricId = metric.Id;
            await Versions.InsertOneAsync(version);
        }
        catch
        {
            await Collection.DeleteOneAsync(x => x.Id == metric.Id);
            throw;
        }

        return true;
    }

    public async Task<bool> TryAddVersionAsync(MetricVersion version)
    {
        return await TryInsertAsync(Versions, version);
    }

    public async Task<ICollection<MetricVersion>> GetVersionsAsync(Guid metricId)
    {
        return await Versions
            .Find(x => x.MetricId == metricId)
            .SortBy(x => x.Version)
            .ToListAsync();
    }

    public async Task<ICollection<MetricVersion>> GetCurrentVersionsAsync(ICollection<Guid> metricIds)
    {
        return await Versions
            .Aggregate()
            .Match(x => metricIds.Contains(x.MetricId))
            .SortByDescending(x => x.Version)
            .Group(x => x.MetricId, x => x.First())
            .ToListAsync();
    }

    public async Task DeleteWithVersionsAsync(Guid id)
    {
        // the metric goes first, so a failure in between leaves unused versions rather than a metric without any
        await Collection.DeleteOneAsync(x => x.Id == id);
        await Versions.DeleteManyAsync(x => x.MetricId == id);
    }

    /// <summary>
    /// Inserts a document, or returns false if it breaks a unique index.
    /// </summary>
    private static async Task<bool> TryInsertAsync<TDocument>(IMongoCollection<TDocument> collection, TDocument document)
    {
        try
        {
            await collection.InsertOneAsync(document);
            return true;
        }
        catch (MongoWriteException ex) when (ex.WriteError.Category == ServerErrorCategory.DuplicateKey)
        {
            return false;
        }
    }
}
