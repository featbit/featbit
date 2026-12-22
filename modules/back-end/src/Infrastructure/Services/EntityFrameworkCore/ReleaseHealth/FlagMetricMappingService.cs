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
}
