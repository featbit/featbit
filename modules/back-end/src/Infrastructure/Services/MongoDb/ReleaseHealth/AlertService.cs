using Application.Bases.Models;
using Application.ReleaseHealth;
using Application.Services.ReleaseHealth;
using Domain.ReleaseHealth;
using MongoDB.Driver;
using MongoDB.Driver.Linq;

namespace Infrastructure.Services.MongoDb.ReleaseHealth;

public class AlertService(MongoDbClient mongoDb) : MongoDbService<Alert>(mongoDb), IAlertService
{
    public async Task<PagedResult<Alert>> GetListAsync(Guid envId, Guid flagId, AlertFilter filter)
    {
        var queryable = Queryable.Where(x => x.EnvId == envId && x.FlagId == flagId);

        if (filter.MetricId.HasValue)
        {
            queryable = queryable.Where(x => x.MetricId == filter.MetricId.Value);
        }

        if (filter.From.HasValue)
        {
            var from = DateTimeOffset.FromUnixTimeMilliseconds(filter.From.Value).UtcDateTime;
            queryable = queryable.Where(x => x.RecoveredAt == null || x.RecoveredAt >= from);
        }

        if (filter.To.HasValue)
        {
            var to = DateTimeOffset.FromUnixTimeMilliseconds(filter.To.Value).UtcDateTime;
            queryable = queryable.Where(x => x.TriggeredAt <= to);
        }

        var totalCount = await queryable.CountAsync();

        var items = await queryable
            .OrderByDescending(x => x.TriggeredAt)
            .ThenBy(x => x.Id)
            .Skip(filter.PageIndex * filter.PageSize)
            .Take(filter.PageSize)
            .ToListAsync();

        return new PagedResult<Alert>(totalCount, items);
    }

    public async Task<bool> TryRecoverAsync(Alert alert)
    {
        var result = await Collection.UpdateOneAsync(
            x => x.Id == alert.Id && x.RecoveredAt == null,
            Builders<Alert>.Update
                .Set(x => x.RecoveredAt, alert.RecoveredAt)
                .Set(x => x.Recovery, alert.Recovery)
        );

        return result.ModifiedCount > 0;
    }
}
