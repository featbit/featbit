using Application.Policies;
using Application.AuditLogs;
using Application.Users;
using Domain.AuditLogs;
namespace Application.Groups;

public class AddGroupMember : IRequest<bool>
{
    public Guid WorkspaceId { get; set; }

    public Guid OrganizationId { get; set; }

    public Guid GroupId { get; set; }

    public Guid MemberId { get; set; }
}

public class AddGroupMemberHandler(
    IGroupService service,
    IamPermissionGuard guard,
    IPublisher publisher,
    ICurrentUser currentUser)
    : IRequestHandler<AddGroupMember, bool>
{
    public async ValueTask<bool> Handle(AddGroupMember request, CancellationToken cancellationToken)
    {
        var group = await service.GetAsync(request.OrganizationId, request.GroupId);

        await guard.EnsureMemberInOrganizationAsync(request.OrganizationId, request.MemberId);

        var previous = await service.GetAuditSnapshotAsync(group);
        var change = new DataChange(previous);

        await service.AddMemberAsync(request.OrganizationId, request.GroupId, request.MemberId);

        var current = await service.GetAuditSnapshotAsync(group);
        var notification = new OnIamResourceChanged(
            request.WorkspaceId,
            request.OrganizationId,
            AuditLogRefTypes.Group,
            Operations.AddGroupMember,
            current,
            change.To(current),
            currentUser.Id
        );
        await publisher.Publish(notification, cancellationToken);

        return true;
    }
}