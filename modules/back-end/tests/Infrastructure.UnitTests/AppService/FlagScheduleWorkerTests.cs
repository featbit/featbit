using Application.Services;
using Domain.AuditLogs;
using Domain.FlagChangeRequests;
using Domain.FlagSchedules;
using Domain.Organizations;
using Infrastructure.AppService;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace Infrastructure.UnitTests.AppService;

public class FlagScheduleWorkerTests
{
    private readonly Mock<IFlagScheduleService> _flagScheduleService = new();
    private readonly Mock<IFeatureFlagAppService> _featureFlagAppService = new();
    private readonly Mock<IFlagChangeRequestService> _flagChangeRequestService = new();
    private readonly Mock<IOrganizationService> _organizationService = new();

    [Fact]
    public async Task OnlyTheInstanceThatClaimsTheScheduleAppliesIt()
    {
        var schedule = CreatePendingSchedule();
        var org = new Organization(Guid.NewGuid(), "org", "org-key");
        _organizationService
            .Setup(x => x.GetAsync(schedule.OrgId))
            .ReturnsAsync(org);
        _flagScheduleService
            .Setup(x => x.FindManyAsync(It.IsAny<System.Linq.Expressions.Expression<Func<FlagSchedule, bool>>>()))
            .ReturnsAsync([schedule]);
        // Two instances poll the same due schedule: only the first claim wins.
        var claimToken = Guid.NewGuid();
        _flagScheduleService
            .SetupSequence(x => x.TryClaimPendingScheduleAsync(schedule.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(claimToken)
            .ReturnsAsync((Guid?)null);
        _flagScheduleService
            .Setup(x => x.CompleteClaimedScheduleAsync(schedule.Id, claimToken, It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var worker = CreateWorker();
        await worker.RunOnceAsync(CancellationToken.None);
        await worker.RunOnceAsync(CancellationToken.None);

        _featureFlagAppService.Verify(
            x => x.ApplyDraftAsync(
                org.WorkspaceId, org.Id, schedule.FlagDraftId, Operations.ApplyFlagSchedule, schedule.CreatorId),
            Times.Once);
        // Completion goes through the claim-fenced write, never the plain
        // update: a stale owner must not overwrite a newer owner's claim.
        _flagScheduleService.Verify(
            x => x.CompleteClaimedScheduleAsync(schedule.Id, claimToken, It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Once);
        _flagScheduleService.Verify(x => x.UpdateAsync(It.IsAny<FlagSchedule>()), Times.Never);
        _flagScheduleService.Verify(
            x => x.ReleaseClaimedScheduleAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task FailedApplyReleasesTheClaimSoALaterTickCanRetry()
    {
        var schedule = CreatePendingSchedule();
        var org = new Organization(Guid.NewGuid(), "org", "org-key");
        _organizationService
            .Setup(x => x.GetAsync(schedule.OrgId))
            .ReturnsAsync(org);
        _flagScheduleService
            .Setup(x => x.FindManyAsync(It.IsAny<System.Linq.Expressions.Expression<Func<FlagSchedule, bool>>>()))
            .ReturnsAsync([schedule]);
        // The first tick claims the schedule but fails to apply; after the
        // release, the schedule is pending again and the next tick succeeds.
        var claimToken = Guid.NewGuid();
        _flagScheduleService
            .Setup(x => x.TryClaimPendingScheduleAsync(schedule.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(claimToken);
        _flagScheduleService
            .Setup(x => x.CompleteClaimedScheduleAsync(schedule.Id, claimToken, It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        _featureFlagAppService
            .SetupSequence(x => x.ApplyDraftAsync(
                It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<Guid>()))
            .ThrowsAsync(new InvalidOperationException("flag update failed"))
            .Returns(Task.CompletedTask);

        // Run both ticks under a cancelled token: the release must still carry
        // a token shutdown cannot cancel, and the test fails if the worker
        // ever leaks the ambient token into the release call.
        using var cancelledCts = new CancellationTokenSource();
        await cancelledCts.CancelAsync();

        var worker = CreateWorker();
        await worker.RunOnceAsync(cancelledCts.Token);
        await worker.RunOnceAsync(cancelledCts.Token);

        // The release carries the claim's own token (a stale owner cannot drop
        // a newer claim) and a token shutdown cannot cancel.
        _flagScheduleService.Verify(
            x => x.ReleaseClaimedScheduleAsync(schedule.Id, claimToken, CancellationToken.None), Times.Once);
        _flagScheduleService.Verify(
            x => x.ReleaseClaimedScheduleAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Once);
        _featureFlagAppService.Verify(
            x => x.ApplyDraftAsync(
                It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<Guid>()),
            Times.Exactly(2));
        _flagScheduleService.Verify(
            x => x.CompleteClaimedScheduleAsync(schedule.Id, claimToken, It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Once);
        _flagScheduleService.Verify(x => x.UpdateAsync(It.IsAny<FlagSchedule>()), Times.Never);
    }

    [Fact]
    public async Task LostClaimAppliesNothing()
    {
        var schedule = CreatePendingSchedule();
        _flagScheduleService
            .Setup(x => x.FindManyAsync(It.IsAny<System.Linq.Expressions.Expression<Func<FlagSchedule, bool>>>()))
            .ReturnsAsync([schedule]);
        _flagScheduleService
            .Setup(x => x.TryClaimPendingScheduleAsync(schedule.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid?)null);

        var worker = CreateWorker();
        await worker.RunOnceAsync(CancellationToken.None);

        _featureFlagAppService.Verify(
            x => x.ApplyDraftAsync(
                It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<Guid>()),
            Times.Never);
        _flagScheduleService.Verify(x => x.UpdateAsync(It.IsAny<FlagSchedule>()), Times.Never);
        _flagScheduleService.Verify(
            x => x.ReleaseClaimedScheduleAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task LostOwnershipMidApplySkipsCompletionAndChangeRequest()
    {
        var schedule = CreatePendingSchedule(changeRequestId: Guid.NewGuid());
        var org = new Organization(Guid.NewGuid(), "org", "org-key");
        _organizationService
            .Setup(x => x.GetAsync(schedule.OrgId))
            .ReturnsAsync(org);
        _flagScheduleService
            .Setup(x => x.FindManyAsync(It.IsAny<System.Linq.Expressions.Expression<Func<FlagSchedule, bool>>>()))
            .ReturnsAsync([schedule]);
        _flagScheduleService
            .Setup(x => x.TryClaimPendingScheduleAsync(schedule.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Guid.NewGuid());
        // The stale-claim sweep handed the schedule to a newer worker between
        // the claim and the completion write: the fenced write matches nothing.
        _flagScheduleService
            .Setup(x => x.CompleteClaimedScheduleAsync(
                schedule.Id, It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var worker = CreateWorker();
        await worker.RunOnceAsync(CancellationToken.None);

        // The draft was applied (its side effects are not transactional), but
        // completion and the change request update are left to the new owner.
        _featureFlagAppService.Verify(
            x => x.ApplyDraftAsync(
                org.WorkspaceId, org.Id, schedule.FlagDraftId, Operations.ApplyFlagSchedule, schedule.CreatorId),
            Times.Once);
        _flagChangeRequestService.Verify(x => x.UpdateAsync(It.IsAny<FlagChangeRequest>()), Times.Never);
        _flagScheduleService.Verify(x => x.UpdateAsync(It.IsAny<FlagSchedule>()), Times.Never);
        _flagScheduleService.Verify(
            x => x.ReleaseClaimedScheduleAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task RequeuesStaleClaimsBeforeLookingForNewWork()
    {
        var callOrder = new List<string>();
        _flagScheduleService
            .Setup(x => x.ReleaseStaleClaimsAsync(It.IsAny<TimeSpan>(), It.IsAny<CancellationToken>()))
            .Callback(() => callOrder.Add("sweep"))
            .Returns(Task.CompletedTask);
        _flagScheduleService
            .Setup(x => x.FindManyAsync(It.IsAny<System.Linq.Expressions.Expression<Func<FlagSchedule, bool>>>()))
            .Callback(() => callOrder.Add("query"))
            .ReturnsAsync(Array.Empty<FlagSchedule>());

        var worker = CreateWorker();
        await worker.RunOnceAsync(CancellationToken.None);

        _flagScheduleService.Verify(
            x => x.ReleaseStaleClaimsAsync(
                It.Is<TimeSpan>(span => span == TimeSpan.FromMinutes(5)), It.IsAny<CancellationToken>()),
            Times.Once);
        // The stale-claim sweep must re-queue abandoned applies before the
        // pending query, or a just-swept schedule would wait a full extra tick.
        Assert.Equal(["sweep", "query"], callOrder);
    }

    private static FlagSchedule CreatePendingSchedule(Guid? changeRequestId = null)
    {
        var creatorId = Guid.NewGuid();
        return new FlagSchedule(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            FlagScheduleStatus.PendingExecution, "due schedule",
            DateTime.UtcNow.AddMinutes(-1), creatorId, changeRequestId);
    }

    private FlagScheduleWorker CreateWorker()
    {
        var serviceProvider = new ServiceCollection()
            .AddSingleton(_flagScheduleService.Object)
            .AddSingleton(_featureFlagAppService.Object)
            .AddSingleton(_flagChangeRequestService.Object)
            .AddSingleton(_organizationService.Object)
            .BuildServiceProvider();

        return new FlagScheduleWorker(serviceProvider, NullLogger<FlagScheduleWorker>.Instance);
    }
}
