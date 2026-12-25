using Application.Services.ReleaseHealth;
using Domain.ReleaseHealth;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Services.EntityFrameworkCore.ReleaseHealth;

public class MetricSnapshotService(AppDbContext dbContext)
    : EntityFrameworkCoreService<MetricSnapshot>(dbContext), IMetricSnapshotService
{
    public async Task<DateTime?> GetLastSucceededAtAsync(Guid bindingId, DateTime since)
    {
        return await Queryable
            .Where(x => x.BindingId == bindingId && x.Status == QueryStatuses.Succeeded && x.QueriedAt >= since)
            .OrderByDescending(x => x.QueriedAt)
            .Select(x => (DateTime?)x.QueriedAt)
            .FirstOrDefaultAsync();
    }

    public async Task DeleteBeforeAsync(DateTime queriedAt)
    {
        await Queryable.Where(x => x.QueriedAt < queriedAt).ExecuteDeleteAsync();
    }
}
