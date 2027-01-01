using Application.Services.ReleaseHealth;
using Application.Users;
using Domain.AuditLogs;
using Domain.ReleaseHealth;

namespace Application.ReleaseHealth;

public class DeleteMetric : IRequest<bool>
{
    public Guid WorkspaceId { get; set; }
    public Guid OrgId { get; set; }
    public Guid ProjectId { get; set; }
    public Guid Id { get; set; }
}

public class DeleteMetricHandler(IMetricService service, ICurrentUser currentUser, IPublisher publisher)
    : IRequestHandler<DeleteMetric, bool>
{
    public async ValueTask<bool> Handle(DeleteMetric request, CancellationToken cancellationToken)
    {
        var metric = await service.GetAsync(request.ProjectId, request.Id);

        await service.DeleteOneAsync(metric.Id);

        var previous = new MetricAuditSnapshot(metric);
        var notification = new OnReleaseHealthChanged(
            request.WorkspaceId, request.OrgId, request.ProjectId, AuditLogRefTypes.ReleaseMetric, Operations.Remove,
            previous, new DataChange(previous), currentUser.Id);
        await publisher.Publish(notification, cancellationToken);

        return true;
    }
}
