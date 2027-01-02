namespace Domain.FlagSchedules;

public class FlagSchedule : FullAuditedEntity
{
    public Guid OrgId { get; set; }

    public Guid EnvId { get; set; }

    public Guid FlagDraftId { get; set; }

    public Guid FlagId { get; set; }

    public string Status { get; set; }

    public string Title { get; set; }

    public DateTime ScheduledTime { get; set; }

    public Guid? ChangeRequestId { get; set; }

    /// <summary>
    ///     Token identifying the instance that currently holds the Applying claim.
    ///     Set atomically by the winning claim; a worker may only release the
    ///     claim whose token it received, so a stale owner cannot drop a newer
    ///     worker's claim.
    /// </summary>
    public Guid? ClaimToken { get; set; }

    // for ef core
    protected FlagSchedule()
    {
    }

    public FlagSchedule(
        Guid orgId,
        Guid envId,
        Guid flagDraftId,
        Guid flagId,
        string status,
        string title,
        DateTime scheduledTime,
        Guid currentUserId,
        Guid? changeRequestId) : base(currentUserId)
    {
        if (!FlagScheduleStatus.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status));
        }

        OrgId = orgId;
        EnvId = envId;
        FlagDraftId = flagDraftId;
        FlagId = flagId;
        Status = status;
        Title = title;
        ScheduledTime = scheduledTime;
        ChangeRequestId = changeRequestId;
    }

    public void PendingExecution(Guid memberId)
    {
        Status = FlagScheduleStatus.PendingExecution;

        MarkAsUpdated(memberId);
    }

    public void Decline(Guid memberId)
    {
        Status = FlagScheduleStatus.Declined;

        MarkAsUpdated(memberId);
    }

    public void Applied(Guid memberId)
    {
        Status = FlagScheduleStatus.Applied;

        MarkAsUpdated(memberId);
    }
}