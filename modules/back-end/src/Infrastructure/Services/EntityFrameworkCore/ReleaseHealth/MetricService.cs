using Application.Services.ReleaseHealth;
using Domain.ReleaseHealth;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Infrastructure.Services.EntityFrameworkCore.ReleaseHealth;

public class MetricService(AppDbContext dbContext)
    : EntityFrameworkCoreService<Metric>(dbContext), IMetricService
{
    private IQueryable<MetricVersion> Versions => QueryableOf<MetricVersion>();

    public async Task<ICollection<Metric>> GetListAsync(Guid projectId)
    {
        return await Queryable
            .Where(x => x.ProjectId == projectId)
            .OrderBy(x => x.Name)
            .ToListAsync();
    }

    public async Task<bool> TryAddAsync(Metric metric, MetricVersion version)
    {
        // EF Core generates the metric id when it is added, so both rows go in one save
        await Set.AddAsync(metric);
        version.MetricId = metric.Id;
        await SetOf<MetricVersion>().AddAsync(version);

        return await TrySaveAsync(metric, version);
    }

    public async Task<bool> TryAddVersionAsync(MetricVersion version)
    {
        await SetOf<MetricVersion>().AddAsync(version);

        return await TrySaveAsync(version);
    }

    public async Task<ICollection<MetricVersion>> GetVersionsAsync(Guid metricId)
    {
        return await Versions
            .Where(x => x.MetricId == metricId)
            .OrderBy(x => x.Version)
            .ToListAsync();
    }

    public async Task<ICollection<MetricVersion>> GetCurrentVersionsAsync(ICollection<Guid> metricIds)
    {
        return await Versions
            .Where(x => metricIds.Contains(x.MetricId))
            .GroupBy(x => x.MetricId)
            .Select(x => x.OrderByDescending(v => v.Version).First())
            .ToListAsync();
    }

    public async Task DeleteWithVersionsAsync(Guid id)
    {
        // the metric goes first, so a failure in between leaves unused versions rather than a metric without any
        await Queryable.Where(x => x.Id == id).ExecuteDeleteAsync();
        await Versions.Where(x => x.MetricId == id).ExecuteDeleteAsync();
    }

    /// <summary>
    /// Saves the added entities, or detaches them and returns false if they break a unique index.
    /// </summary>
    private async Task<bool> TrySaveAsync(params object[] entities)
    {
        try
        {
            await SaveChangesAsync();
            return true;
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
                                           {
                                               SqlState: PostgresErrorCodes.UniqueViolation
                                           })
        {
            foreach (var entity in entities)
            {
                DbContext.Entry(entity).State = EntityState.Detached;
            }

            return false;
        }
    }
}
