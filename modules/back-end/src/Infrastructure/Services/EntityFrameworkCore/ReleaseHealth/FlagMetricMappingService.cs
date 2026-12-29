using Application.Services.ReleaseHealth;
using Domain.ReleaseHealth;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Services.EntityFrameworkCore.ReleaseHealth;

public class FlagMetricMappingService(AppDbContext dbContext)
    : EntityFrameworkCoreService<FlagMetricMapping>(dbContext), IFlagMetricMappingService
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

    public async Task SaveResultsAsync(FlagMetricMapping mapping)
    {
        await Queryable
            .Where(x => x.Id == mapping.Id && x.UpdatedAt == mapping.UpdatedAt)
            .ExecuteUpdateAsync(setters => setters.SetProperty(x => x.RuleResults, mapping.RuleResults));
    }
}
