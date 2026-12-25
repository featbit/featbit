using Application.Policies;
using Application.AuditLogs;
using Application.Users;
using Domain.AuditLogs;

namespace Application.Groups;

public class RemoveGroupMember : IRequest<bool>
{
    public Guid WorkspaceId { get; set; }

    public Guid OrganizationId { get; set; }

    public Guid GroupId { get; set; }

    public Guid MemberId { get; set; }
}

public class RemoveGroupMemberHandler(
    IGroupService service,
    IamPermissionGuard guard,
    IPublisher publisher,
    ICurrentUser currentUser)
    : IRequestHandler<RemoveGroupMember, bool>
{
    public async ValueTask<bool> Handle(RemoveGroupMember request, CancellationToken cancellationToken)
    {
        var group = await service.GetAsync(request.OrganizationId, request.GroupId);

        await guard.EnsureMemberInOrganizationAsync(request.OrganizationId, request.MemberId);

        var previous = await service.GetAuditSnapshotAsync(group);
        var change = new DataChange(previous);

        await service.RemoveMemberAsync(request.GroupId, request.MemberId);

        var current = await service.GetAuditSnapshotAsync(group);
        var notification = new OnIamResourceChanged(
            request.WorkspaceId,
            request.OrganizationId,
            AuditLogRefTypes.Group,
            Operations.RemoveGroupMember,
            current,
            change.To(current),
            currentUser.Id
        );
        await publisher.Publish(notification, cancellationToken);

        return true;
    }
}