using Application.Services.ReleaseHealth;
using Domain.ReleaseHealth;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Infrastructure.Services.EntityFrameworkCore.ReleaseHealth;

public class SourceBindingService(AppDbContext dbContext)
    : EntityFrameworkCoreService<SourceBinding>(dbContext), ISourceBindingService
{
    public async Task<SourceBinding> GetCurrentAsync(Guid envId, Guid metricVersionId)
    {
        return await Queryable
            .Where(x => x.EnvId == envId && x.MetricVersionId == metricVersionId)
            .OrderByDescending(x => x.Revision)
            .FirstOrDefaultAsync();
    }

    public async Task<bool> TryAddAsync(SourceBinding binding)
    {
        await Set.AddAsync(binding);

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
            DbContext.Entry(binding).State = EntityState.Detached;
            return false;
        }
    }
}
