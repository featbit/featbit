using Application.AuditLogs;
using Application.Users;
using Domain.AuditLogs;
namespace Application.Policies;

public class DeletePolicy : IRequest<bool>
{
    public Guid WorkspaceId { get; set; }

    public Guid OrganizationId { get; set; }

    public Guid PolicyId { get; set; }
}

public class DeletePolicyHandler(
    IPolicyService service,
    IamPermissionGuard guard,
    IPublisher publisher,
    ICurrentUser currentUser)
    : IRequestHandler<DeletePolicy, bool>
{
    public async ValueTask<bool> Handle(DeletePolicy request, CancellationToken cancellationToken)
    {
        var policy = await service.GetAsync(request.OrganizationId, request.PolicyId);

        // Only customer-managed policies in the current organization can be changed.
        IamPermissionGuard.EnsurePolicyEditable(policy);

        // Deleting a default policy would prevent new members from joining the organization.
        await guard.EnsurePolicyNotDefaultAsync(request.OrganizationId, request.PolicyId);

        var previous = await service.GetAuditSnapshotAsync(policy);
        var change = new DataChange(previous);

        await service.DeleteAsync(request.PolicyId);

        var notification = new OnIamResourceChanged(
            request.WorkspaceId,
            request.OrganizationId,
            AuditLogRefTypes.Policy,
            Operations.DeletePolicy,
            previous,
            change.To(null),
            currentUser.Id
        );
        await publisher.Publish(notification, cancellationToken);

        return true;
    }
}