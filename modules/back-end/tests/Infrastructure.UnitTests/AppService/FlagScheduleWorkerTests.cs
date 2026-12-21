using Application.Services;
using Domain.AuditLogs;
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

        var worker = CreateWorker();
        await worker.RunOnceAsync(CancellationToken.None);
        await worker.RunOnceAsync(CancellationToken.None);

        _featureFlagAppService.Verify(
            x => x.ApplyDraftAsync(
                org.WorkspaceId, org.Id, schedule.FlagDraftId, Operations.ApplyFlagSchedule, schedule.CreatorId),
            Times.Once);
        _flagScheduleService.Verify(x => x.UpdateAsync(schedule), Times.Once);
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
        _featureFlagAppService
            .SetupSequence(x => x.ApplyDraftAsync(
                It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<Guid>()))
            .ThrowsAsync(new InvalidOperationException("flag update failed"))
            .Returns(Task.CompletedTask);

        var worker = CreateWorker();
        await worker.RunOnceAsync(CancellationToken.None);
        await worker.RunOnceAsync(CancellationToken.None);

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
        _flagScheduleService.Verify(x => x.UpdateAsync(schedule), Times.Once);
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
    public async Task RequeuesStaleClaimsBeforeLookingForNewWork()
    {
        _flagScheduleService
            .Setup(x => x.FindManyAsync(It.IsAny<System.Linq.Expressions.Expression<Func<FlagSchedule, bool>>>()))
            .ReturnsAsync(Array.Empty<FlagSchedule>());

        var worker = CreateWorker();
        await worker.RunOnceAsync(CancellationToken.None);

        _flagScheduleService.Verify(
            x => x.ReleaseStaleClaimsAsync(It.IsAny<TimeSpan>(), It.IsAny<CancellationToken>()), Times.Once);
        _flagScheduleService.Verify(
            x => x.ReleaseStaleClaimsAsync(
                It.Is<TimeSpan>(span => span == TimeSpan.FromMinutes(5)), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    private static FlagSchedule CreatePendingSchedule()
    {
        var creatorId = Guid.NewGuid();
        return new FlagSchedule(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            FlagScheduleStatus.PendingExecution, "due schedule",
            DateTime.UtcNow.AddMinutes(-1), creatorId, null);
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