using Application.Policies;
using Application.AuditLogs;
using Application.Users;
using Domain.AuditLogs;
namespace Application.Groups;

public class AddGroupPolicy : IRequest<bool>
{
    public Guid WorkspaceId { get; set; }

    public Guid OrganizationId { get; set; }

    public Guid GroupId { get; set; }

    public Guid PolicyId { get; set; }
}

public class AddGroupPolicyHandler(
    IGroupService service,
    IamPermissionGuard guard,
    IPublisher publisher,
    ICurrentUser currentUser)
    : IRequestHandler<AddGroupPolicy, bool>
{
    public async ValueTask<bool> Handle(AddGroupPolicy request, CancellationToken cancellationToken)
    {
        var group = await service.GetAsync(request.OrganizationId, request.GroupId);

        await guard.EnsurePolicyAccessibleAsync(request.OrganizationId, request.PolicyId);

        var previous = await service.GetAuditSnapshotAsync(group);
        var change = new DataChange(previous);

        await service.AddPolicyAsync(request.GroupId, request.PolicyId);

        var current = await service.GetAuditSnapshotAsync(group);
        var notification = new OnIamResourceChanged(
            request.WorkspaceId,
            request.OrganizationId,
            AuditLogRefTypes.Group,
            Operations.AddGroupPolicy,
            current,
            change.To(current),
            currentUser.Id
        );
        await publisher.Publish(notification, cancellationToken);

        return true;
    }
}