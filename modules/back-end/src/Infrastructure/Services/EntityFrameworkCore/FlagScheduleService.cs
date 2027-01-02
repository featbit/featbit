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

    public async Task<Guid?> TryClaimPendingScheduleAsync(Guid id, CancellationToken cancellationToken = default)
    {
        // One conditional UPDATE: the instance whose statement flips the row
        // from PendingExecution to Applying owns the schedule, and every other
        // instance's statement updates zero rows. No read-then-write window.
        // The claim token is stamped by the same statement, so ownership is
        // never separable from the status flip.
        var claimToken = Guid.NewGuid();

        var claimed = await SetOf<FlagSchedule>()
            .Where(x => x.Id == id && x.Status == FlagScheduleStatus.PendingExecution)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(x => x.Status, FlagScheduleStatus.Applying)
                .SetProperty(x => x.ClaimToken, claimToken)
                .SetProperty(x => x.UpdatedAt, DateTime.UtcNow)
            , cancellationToken);

        return claimed == 1 ? claimToken : null;
    }

    public async Task ReleaseClaimedScheduleAsync(Guid id, Guid claimToken, CancellationToken cancellationToken = default)
    {
        // Only the claim the releasing worker acquired is dropped; a stale
        // owner whose claim was taken over cannot undo the newer worker's
        // claim.
        await SetOf<FlagSchedule>()
            .Where(x => x.Id == id && x.Status == FlagScheduleStatus.Applying && x.ClaimToken == claimToken)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(x => x.Status, FlagScheduleStatus.PendingExecution)
                .SetProperty(x => x.ClaimToken, (Guid?)null)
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

    public async Task<bool> CompleteClaimedScheduleAsync(Guid id, Guid claimToken, Guid updatorId, CancellationToken cancellationToken = default)
    {
        // The success write is fenced like the release: it only lands while
        // this caller still owns the claim, so a stale owner cannot overwrite
        // the newer owner's Applying state (and clear its token) mid-apply.
        var completed = await SetOf<FlagSchedule>()
            .Where(x => x.Id == id && x.Status == FlagScheduleStatus.Applying && x.ClaimToken == claimToken)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(x => x.Status, FlagScheduleStatus.Applied)
                .SetProperty(x => x.ClaimToken, (Guid?)null)
                .SetProperty(x => x.UpdatorId, updatorId)
                .SetProperty(x => x.UpdatedAt, DateTime.UtcNow)
            , cancellationToken);

        if (completed == 1)
        {
            return true;
        }

        // A zero-row result is not always lost ownership. With
        // EnableRetryOnFailure a transient failure can follow a completion
        // that already committed, and the retried statement then updates zero
        // rows. Applied is terminal and only a fenced completion writes it,
        // so an already Applied schedule says this completion landed.
        return await SetOf<FlagSchedule>()
            .AnyAsync(x => x.Id == id && x.Status == FlagScheduleStatus.Applied, cancellationToken);
    }
}