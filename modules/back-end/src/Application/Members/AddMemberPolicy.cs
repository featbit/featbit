using Application.Policies;
using Application.AuditLogs;
using Application.Users;
using Domain.AuditLogs;
using Domain.Members;

namespace Application.Members;

public class AddMemberPolicy : IRequest<bool>
{
    public Guid WorkspaceId { get; set; }

    public Guid OrganizationId { get; set; }

    public Guid MemberId { get; set; }

    public Guid PolicyId { get; set; }
}

public class AddMemberPolicyHandler(
    IMemberService service,
    IamPermissionGuard guard,
    IPublisher publisher,
    ICurrentUser currentUser)
    : IRequestHandler<AddMemberPolicy, bool>
{
    public async ValueTask<bool> Handle(AddMemberPolicy request, CancellationToken cancellationToken)
    {
        await guard.EnsureMemberPolicyChangeAllowedAsync(request.OrganizationId, request.MemberId, request.PolicyId);

        var previous = await service.GetAuditSnapshotAsync(request.MemberId, request.OrganizationId);
        var change = new DataChange(previous);

        var policy = new MemberPolicy(request.OrganizationId, request.MemberId, request.PolicyId);

        await service.AddPolicyAsync(policy);

        var current = await service.GetAuditSnapshotAsync(request.MemberId, request.OrganizationId);
        var notification = new OnIamResourceChanged(
            request.WorkspaceId,
            request.OrganizationId,
            AuditLogRefTypes.Member,
            Operations.AddMemberPolicy,
            current ?? previous,
            change.To(current),
            currentUser.Id
        );
        await publisher.Publish(notification, cancellationToken);

        return true;
    }
}