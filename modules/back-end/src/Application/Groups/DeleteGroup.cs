using Application.AuditLogs;
using Application.Policies;
using Application.Users;
using Domain.AuditLogs;
namespace Application.Groups;

public class DeleteGroup : IRequest<bool>
{
    public Guid WorkspaceId { get; set; }

    public Guid OrganizationId { get; set; }

    public Guid Id { get; set; }
}

public class DeleteGroupHandler(
    IGroupService service,
    IamPermissionGuard guard,
    IPublisher publisher,
    ICurrentUser currentUser)
    : IRequestHandler<DeleteGroup, bool>
{
    public async ValueTask<bool> Handle(DeleteGroup request, CancellationToken cancellationToken)
    {
        var group = await service.GetAsync(request.OrganizationId, request.Id);

        // Deleting a default group would prevent new members from joining the organization.
        await guard.EnsureGroupNotDefaultAsync(request.OrganizationId, request.Id);

        var previous = await service.GetAuditSnapshotAsync(group);
        var change = new DataChange(previous);

        await service.DeleteAsync(request.Id);

        var notification = new OnIamResourceChanged(
            request.WorkspaceId,
            request.OrganizationId,
            AuditLogRefTypes.Group,
            Operations.DeleteGroup,
            previous,
            change.To(null),
            currentUser.Id
        );
        await publisher.Publish(notification, cancellationToken);

        return true;
    }
}
