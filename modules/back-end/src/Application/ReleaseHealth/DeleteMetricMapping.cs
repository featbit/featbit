using Application.Bases.Exceptions;
using Application.Services.ReleaseHealth;
using Application.Users;
using Domain.AuditLogs;
using Domain.ReleaseHealth;

namespace Application.ReleaseHealth;

public class DeleteMetricMapping : IRequest<bool>
{
    public Guid WorkspaceId { get; set; }
    public Guid OrgId { get; set; }
    public Guid EnvId { get; set; }
    public string Key { get; set; }
    public Guid Id { get; set; }
}

public class DeleteMetricMappingHandler(
    IFeatureFlagService flags, IFlagMetricMappingService mappings, ICurrentUser currentUser, IPublisher publisher)
    : IRequestHandler<DeleteMetricMapping, bool>
{
    public async ValueTask<bool> Handle(DeleteMetricMapping request, CancellationToken cancellationToken)
    {
        var flag = await flags.GetAsync(request.EnvId, request.Key);
        var mapping = await mappings.GetAsync(request.Id);
        if (mapping.FlagId != flag.Id)
        {
            throw new EntityNotFoundException(nameof(FlagMetricMapping), request.Id.ToString());
        }

        var previous = await mappings.GetAuditSnapshotAsync(mapping, flag);
        await mappings.DeleteOneAsync(mapping.Id);

        var notification = new OnReleaseHealthChanged(
            request.WorkspaceId, request.OrgId, request.EnvId, AuditLogRefTypes.FlagReleaseMetric, Operations.Remove,
            previous, new DataChange(previous), currentUser.Id);
        await publisher.Publish(notification, cancellationToken);

        return true;
    }
}
