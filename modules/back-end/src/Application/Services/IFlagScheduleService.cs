using Domain.FlagSchedules;

namespace Application.Services;

public interface IFlagScheduleService : IService<FlagSchedule>
{
    Task DeleteAsync(Guid id);

    /// <summary>
    ///     Atomically moves one schedule from PendingExecution to Applying so that
    ///     only the winning API instance applies it, however many instances poll.
    /// </summary>
    /// <returns>true when this caller won the claim, false when another instance holds it.</returns>
    Task<bool> TryClaimPendingScheduleAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Hands a claimed schedule back to PendingExecution after a failed apply,
    ///     so a later tick (of any instance) can retry it.
    /// </summary>
    Task ReleaseClaimedScheduleAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Re-queues Applying schedules whose claim was abandoned (the applying
    ///     instance crashed mid-apply) by their claim age.
    /// </summary>
    Task ReleaseStaleClaimsAsync(TimeSpan staleAfter, CancellationToken cancellationToken = default);
}