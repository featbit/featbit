using Application.Bases.Exceptions;
using Application.Services.ReleaseHealth;
using Domain.ReleaseHealth;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Services.EntityFrameworkCore.ReleaseHealth;

public class MetricSourceService(AppDbContext dbContext)
    : EntityFrameworkCoreService<MetricSource>(dbContext), IMetricSourceService
{
    public async Task<MetricSource> GetAsync(Guid envId, Guid id)
    {
        var metricSource = await FindOneAsync(x => x.EnvId == envId && x.Id == id);

        return metricSource ?? throw new EntityNotFoundException(nameof(MetricSource), id.ToString());
    }

    public async Task<ICollection<MetricSource>> GetListAsync(Guid envId)
    {
        return await Queryable
            .Where(x => x.EnvId == envId)
            .OrderBy(x => x.Name)
            .ToListAsync();
    }

    public async Task<bool> UpdateKeepingCredentialAsync(MetricSource metricSource)
    {
        var updated = await Queryable
            .Where(x => x.Id == metricSource.Id && x.Credential == metricSource.Credential)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(x => x.Name, metricSource.Name)
                .SetProperty(x => x.ProviderType, metricSource.ProviderType)
                .SetProperty(x => x.Settings, metricSource.Settings)
                .SetProperty(x => x.UpdatedAt, metricSource.UpdatedAt)
            );

        return updated > 0;
    }
}
