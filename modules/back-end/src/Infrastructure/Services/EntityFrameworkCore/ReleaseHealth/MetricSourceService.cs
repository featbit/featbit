using Application.Services.ReleaseHealth;
using Domain.ReleaseHealth;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Services.EntityFrameworkCore.ReleaseHealth;

public class MetricSourceService(AppDbContext dbContext)
    : EntityFrameworkCoreService<MetricSource>(dbContext), IMetricSourceService
{
    public async Task<ICollection<MetricSource>> GetListAsync(Guid envId)
    {
        return await Queryable
            .Where(x => x.EnvId == envId)
            .OrderBy(x => x.Name)
            .ToListAsync();
    }
}
