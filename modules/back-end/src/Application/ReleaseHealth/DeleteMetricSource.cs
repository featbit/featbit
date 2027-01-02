using Application.Services.ReleaseHealth;
using Application.Users;
using Domain.AuditLogs;
using Domain.ReleaseHealth;

namespace Application.ReleaseHealth;

public class DeleteMetricSource : IRequest<bool>
{
    public Guid WorkspaceId { get; set; }
    public Guid OrgId { get; set; }
    public Guid EnvId { get; set; }
    public Guid Id { get; set; }
}

public class DeleteMetricSourceHandler(IMetricSourceService service, ICurrentUser currentUser, IPublisher publisher)
    : IRequestHandler<DeleteMetricSource, bool>
{
    public async ValueTask<bool> Handle(DeleteMetricSource request, CancellationToken cancellationToken)
    {
        var metricSource = await service.GetAsync(request.EnvId, request.Id);

        await service.DeleteOneAsync(metricSource.Id);

        var previous = new SourceAuditSnapshot(metricSource);
        var notification = new OnReleaseHealthChanged(
            request.WorkspaceId, request.OrgId, request.EnvId, AuditLogRefTypes.ReleaseMetricSource, Operations.Remove,
            previous, new DataChange(previous), currentUser.Id);
        await publisher.Publish(notification, cancellationToken);

        return true;
    }
}
