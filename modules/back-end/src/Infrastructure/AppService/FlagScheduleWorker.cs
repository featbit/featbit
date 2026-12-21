using Domain.AuditLogs;
using Domain.FlagSchedules;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Infrastructure.AppService;

public class FlagScheduleWorker(IServiceProvider serviceProvider, ILogger<FlagScheduleWorker> logger)
    : BackgroundService
{
    // How long a schedule may sit in Applying before its claim is considered
    // abandoned (the applying instance crashed mid-apply) and handed back.
    private static readonly TimeSpan StaleClaimAfter = TimeSpan.FromMinutes(5);

    private readonly PeriodicTimer _timer = new(TimeSpan.FromSeconds(45));

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (await _timer.WaitForNextTickAsync(stoppingToken))
        {
            await RunOnceAsync(stoppingToken);
        }
    }

    public override Task StopAsync(CancellationToken cancellationToken)
    {
        logger.LogInformation("Stopping flag schedule worker...");

        // This will cause any active call to WaitForNextTickAsync() to return false immediately.
        _timer.Dispose();

        // This will cancel the stoppingToken and await ExecuteAsync(stoppingToken).
        return base.StopAsync(cancellationToken);
    }

    public async Task RunOnceAsync(CancellationToken cancellationToken)
    {
        using var scope = serviceProvider.CreateScope();
        var flagScheduleService = scope.ServiceProvider.GetRequiredService<IFlagScheduleService>();
        var featureFlagAppService = scope.ServiceProvider.GetRequiredService<IFeatureFlagAppService>();
        var flagChangeRequestService = scope.ServiceProvider.GetRequiredService<IFlagChangeRequestService>();
        var organizationService = scope.ServiceProvider.GetRequiredService<IOrganizationService>();

        try
        {
            // Re-queue claims whose apply was abandoned by a crashed instance
            // before looking for new work.
            await flagScheduleService.ReleaseStaleClaimsAsync(StaleClaimAfter, cancellationToken);

            var pendingSchedules = await flagScheduleService.FindManyAsync(
                x => x.Status == FlagScheduleStatus.PendingExecution && x.ScheduledTime <= DateTime.UtcNow
            );

            foreach (var schedule in pendingSchedules)
            {
                try
                {
                    // Only the instance that flips the schedule from
                    // PendingExecution to Applying owns it; every other
                    // instance skips it without applying anything. The claim
                    // token proves ownership on release, so a stale owner
                    // whose claim was taken over cannot drop the newer one.
                    var claimToken = await flagScheduleService.TryClaimPendingScheduleAsync(schedule.Id, cancellationToken);
                    if (claimToken is null)
                    {
                        continue;
                    }

                    try
                    {
                        await ApplyScheduleAsync(schedule);
                    }
                    catch
                    {
                        // Give the schedule back so a later tick (of any
                        // instance) can retry it. The release must survive a
                        // shutdown-cancelled token, or the schedule would be
                        // stranded in Applying until the stale-claim sweep.
                        await flagScheduleService.ReleaseClaimedScheduleAsync(
                            schedule.Id, claimToken.Value, CancellationToken.None);
                        throw;
                    }

                    logger.LogInformation(
                        "{ScheduleId}:{ScheduleTitle}: Flag schedule has been applied.", schedule.Id,
                        schedule.Title
                    );
                }
                catch (Exception ex)
                {
                    logger.LogError(ex,
                        "{ScheduleId}:{ScheduleTitle}: Error occurred while applying flag schedule.",
                        schedule.Id, schedule.Title
                    );
                }
            }
        }
        catch (OperationCanceledException)
        {
            // ignore operation has been canceled exception
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error occurred while processing flag schedule.");
        }

        return;

        async Task ApplyScheduleAsync(FlagSchedule schedule)
        {
            // apply flag draft
            var organization = await organizationService.GetAsync(schedule.OrgId);
            await featureFlagAppService.ApplyDraftAsync(
                organization.WorkspaceId, organization.Id, schedule.FlagDraftId, Operations.ApplyFlagSchedule, schedule.CreatorId
            );

            // update schedule status
            schedule.Applied(schedule.CreatorId);
            await flagScheduleService.UpdateAsync(schedule);

            // update change request status
            if (schedule.ChangeRequestId.HasValue)
            {
                var changeRequest = await flagChangeRequestService.GetAsync(schedule.ChangeRequestId.Value);
                changeRequest.Applied(schedule.CreatorId);
                await flagChangeRequestService.UpdateAsync(changeRequest);
            }
        }
    }
}
