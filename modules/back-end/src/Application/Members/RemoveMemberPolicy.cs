using Application.Policies;
using Application.AuditLogs;
using Application.Users;
using Domain.AuditLogs;
namespace Application.Members;

public class RemoveMemberPolicy : IRequest<bool>
{
    public Guid WorkspaceId { get; set; }

    public Guid OrganizationId { get; set; }

    public Guid MemberId { get; set; }

    public Guid PolicyId { get; set; }
}

public class RemoveMemberPolicyHandler(
    IMemberService service,
    IamPermissionGuard guard,
    IPublisher publisher,
    ICurrentUser currentUser)
    : IRequestHandler<RemoveMemberPolicy, bool>
{
    public async ValueTask<bool> Handle(RemoveMemberPolicy request, CancellationToken cancellationToken)
    {
        await guard.EnsureMemberPolicyChangeAllowedAsync(request.OrganizationId, request.MemberId, request.PolicyId);

        var previous = await service.GetAuditSnapshotAsync(request.MemberId, request.OrganizationId);
        var change = new DataChange(previous);

        await service.RemovePolicyAsync(request.OrganizationId, request.MemberId, request.PolicyId);

        var current = await service.GetAuditSnapshotAsync(request.MemberId, request.OrganizationId);
        var notification = new OnIamResourceChanged(
            request.WorkspaceId,
            request.OrganizationId,
            AuditLogRefTypes.Member,
            Operations.RemoveMemberPolicy,
            current ?? previous,
            change.To(current),
            currentUser.Id
        );
        await publisher.Publish(notification, cancellationToken);

        return true;
    }
}