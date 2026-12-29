using Application.Bases.Models;
using Application.ReleaseHealth;
using Application.Services.ReleaseHealth;
using Domain.ReleaseHealth;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Services.EntityFrameworkCore.ReleaseHealth;

public class AlertService(AppDbContext dbContext) : EntityFrameworkCoreService<Alert>(dbContext), IAlertService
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
        var updated = await Queryable
            .Where(x => x.Id == alert.Id && x.RecoveredAt == null)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(x => x.RecoveredAt, alert.RecoveredAt)
                .SetProperty(x => x.Recovery, alert.Recovery)
            );

        return updated > 0;
    }
}
