using Application.Policies;
using Application.AuditLogs;
using Application.Users;
using Domain.AuditLogs;

namespace Application.Members;

public class RemoveFromOrganization : IRequest<bool>
{
    public Guid WorkspaceId { get; set; }

    public Guid OrganizationId { get; set; }

    public Guid MemberId { get; set; }
}

public class RemoveFromOrganizationHandler(
    IOrganizationService organizationService,
    IMemberService memberService,
    IamPermissionGuard guard,
    ISender mediator,
    IPublisher publisher,
    ICurrentUser currentUser)
    : IRequestHandler<RemoveFromOrganization, bool>
{
    public async ValueTask<bool> Handle(RemoveFromOrganization request, CancellationToken cancellationToken)
    {
        await guard.EnsureMemberInOrganizationAsync(request.OrganizationId, request.MemberId);

        var previous = await memberService.GetAuditSnapshotAsync(request.MemberId, request.OrganizationId);
        var change = new DataChange(previous);
        await memberService.DeleteAsync(request.OrganizationId, request.MemberId);

        var notification = new OnIamResourceChanged(
            request.WorkspaceId,
            request.OrganizationId,
            AuditLogRefTypes.Member,
            Operations.RemoveFromOrganization,
            previous,
            change.To(null),
            currentUser.Id
        );
        await publisher.Publish(notification, cancellationToken);

        var organizations = 
            await organizationService.GetUserOrganizationsAsync(request.WorkspaceId, request.MemberId);
        if (organizations.Count == 0)
        {
            await mediator.Send(new RemoveFromWorkspace
            {
                WorkspaceId = request.WorkspaceId,
                MemberId = request.MemberId
            }, cancellationToken);
        }

        return true;
    }
}