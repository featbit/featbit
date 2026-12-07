using Application.Bases.Exceptions;
using Domain.ReleaseMetricSourceConnections;
using MongoDB.Driver;

namespace Infrastructure.Services.MongoDb;

public class ReleaseMetricSourceConnectionService(MongoDbClient mongoDb)
    : MongoDbService<ReleaseMetricSourceConnection>(mongoDb), IReleaseMetricSourceConnectionService
{
    // Use explicit "IsDeleted == false" to match the partial index; the driver translates !x.IsDeleted to $ne: true.
    public async Task<ICollection<ReleaseMetricSourceConnection>> GetListAsync(Guid envId)
    {
        return await Collection
            .Find(x => x.EnvId == envId && x.IsDeleted == false)
            .SortBy(x => x.Name)
            .ToListAsync();
    }

    public async Task<ReleaseMetricSourceConnection> GetAsync(Guid envId, Guid id)
    {
        var connection = await Collection
            .Find(x => x.EnvId == envId && x.Id == id && x.IsDeleted == false)
            .FirstOrDefaultAsync();
        if (connection == null)
        {
            throw new EntityNotFoundException(nameof(ReleaseMetricSourceConnection), $"{envId}-{id}");
        }

        return connection;
    }
}
