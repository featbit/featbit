using Domain.FlagSchedules;

namespace Application.Services;

public interface IFlagScheduleService : IService<FlagSchedule>
{
    Task DeleteAsync(Guid id);

    /// <summary>
    ///     Atomically moves one schedule from PendingExecution to Applying so that
    ///     only the winning API instance applies it, however many instances poll.
    ///     The winner receives its claim token; the token must be handed back when
    ///     releasing, so a stale owner cannot drop a newer worker's claim.
    /// </summary>
    /// <returns>
    ///     The claim token when this caller won the claim, null when another
    ///     instance holds it.
    /// </returns>
    Task<Guid?> TryClaimPendingScheduleAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Hands a claimed schedule back to PendingExecution after a failed apply,
    ///     so a later tick (of any instance) can retry it. Only the claim whose
    ///     token matches is released.
    /// </summary>
    Task ReleaseClaimedScheduleAsync(Guid id, Guid claimToken, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Re-queues Applying schedules whose claim was abandoned (the applying
    ///     instance crashed mid-apply) by their claim age.
    /// </summary>
    Task ReleaseStaleClaimsAsync(TimeSpan staleAfter, CancellationToken cancellationToken = default);
}