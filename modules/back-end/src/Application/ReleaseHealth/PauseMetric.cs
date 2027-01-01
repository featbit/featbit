using Application.Bases.Exceptions;
using Application.Services.ReleaseHealth;
using Application.Users;
using Domain.AuditLogs;
using Domain.ReleaseHealth;

namespace Application.ReleaseHealth;

/// <summary>
/// Pauses a metric in an environment, for every flag that uses it there. The environment must have a source binding for it.
/// </summary>
public class PauseMetric : IRequest<bool>
{
    public Guid WorkspaceId { get; set; }
    public Guid OrgId { get; set; }
    public Guid EnvId { get; set; }
    public Guid MetricId { get; set; }
}

public class PauseMetricHandler(
    IMetricService metrics, IMetricMonitorService monitors, ICurrentUser currentUser, IPublisher publisher)
    : IRequestHandler<PauseMetric, bool>
{
    public async ValueTask<bool> Handle(PauseMetric request, CancellationToken cancellationToken)
    {
        var monitor = await monitors.FindOneAsync(x => x.EnvId == request.EnvId && x.MetricId == request.MetricId);
        if (monitor == null)
        {
            throw new EntityNotFoundException(nameof(MetricMonitor), request.MetricId.ToString());
        }

        var metric = await metrics.FindOneAsync(x => x.Id == request.MetricId);
        var change = new DataChange(new MonitorAuditSnapshot(monitor, metric));

        monitor.Pause();
        await monitors.UpdateAsync(monitor);

        var current = new MonitorAuditSnapshot(monitor, metric);
        var notification = new OnReleaseHealthChanged(
            request.WorkspaceId, request.OrgId, request.EnvId, AuditLogRefTypes.ReleaseMetricMonitor, Operations.Pause,
            current, change.To(current), currentUser.Id);
        await publisher.Publish(notification, cancellationToken);

        return true;
    }
}
