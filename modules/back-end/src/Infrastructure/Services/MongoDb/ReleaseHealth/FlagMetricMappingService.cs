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
}
