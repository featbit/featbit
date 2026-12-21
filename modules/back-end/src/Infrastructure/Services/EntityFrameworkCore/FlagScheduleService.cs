using Domain.FlagChangeRequests;
using Domain.FlagSchedules;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Services.EntityFrameworkCore;

public class FlagScheduleService(AppDbContext dbContext)
    : EntityFrameworkCoreService<FlagSchedule>(dbContext), IFlagScheduleService
{
    public async Task DeleteAsync(Guid id)
    {
        await DeleteOneAsync(id);

        // delete related flag change requests
        await SetOf<FlagChangeRequest>().Where(x => x.ScheduleId == id).ExecuteDeleteAsync();
    }

    public async Task<bool> TryClaimPendingScheduleAsync(Guid id, CancellationToken cancellationToken = default)
    {
        // One conditional UPDATE: the instance whose statement flips the row
        // from PendingExecution to Applying owns the schedule, and every other
        // instance's statement updates zero rows. No read-then-write window.
        var claimed = await SetOf<FlagSchedule>()
            .Where(x => x.Id == id && x.Status == FlagScheduleStatus.PendingExecution)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(x => x.Status, FlagScheduleStatus.Applying)
                .SetProperty(x => x.UpdatedAt, DateTime.UtcNow)
            , cancellationToken);

        return claimed == 1;
    }

    public async Task ReleaseClaimedScheduleAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await SetOf<FlagSchedule>()
            .Where(x => x.Id == id && x.Status == FlagScheduleStatus.Applying)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(x => x.Status, FlagScheduleStatus.PendingExecution)
                .SetProperty(x => x.UpdatedAt, DateTime.UtcNow)
            , cancellationToken);
    }

    public async Task ReleaseStaleClaimsAsync(TimeSpan staleAfter, CancellationToken cancellationToken = default)
    {
        // A claim whose apply has not finished within staleAfter was abandoned
        // (the applying instance crashed mid-apply): hand the schedule back.
        var staleBefore = DateTime.UtcNow - staleAfter;

        await SetOf<FlagSchedule>()
            .Where(x => x.Status == FlagScheduleStatus.Applying && x.UpdatedAt < staleBefore)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(x => x.Status, FlagScheduleStatus.PendingExecution)
                .SetProperty(x => x.UpdatedAt, DateTime.UtcNow)
            , cancellationToken);
    }
}