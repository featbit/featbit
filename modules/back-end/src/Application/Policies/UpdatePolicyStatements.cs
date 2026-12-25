using Application.AuditLogs;
using Application.Users;
using Domain.AuditLogs;
using Domain.Policies;

namespace Application.Policies;

public class UpdatePolicyStatements : IRequest<PolicyVm>
{
    public Guid WorkspaceId { get; set; }

    public Guid OrganizationId { get; set; }

    public Guid PolicyId { get; set; }

    public ICollection<PolicyStatement> Statements { get; set; }
}

public class UpdatePolicyStatementsHandler(
    IPolicyService service,
    IPublisher publisher,
    ICurrentUser currentUser)
    : IRequestHandler<UpdatePolicyStatements, PolicyVm>
{
    public async ValueTask<PolicyVm> Handle(UpdatePolicyStatements request, CancellationToken cancellationToken)
    {
        var policy = await service.GetAsync(request.OrganizationId, request.PolicyId);

        // Only customer-managed policies in the current organization can be changed.
        IamPermissionGuard.EnsurePolicyEditable(policy);

        var previous = await service.GetAuditSnapshotAsync(policy);
        var change = new DataChange(previous);

        policy.UpdateStatements(request.Statements);

        await service.UpdateAsync(policy);

        var current = await service.GetAuditSnapshotAsync(policy);
        var notification = new OnIamResourceChanged(
            request.WorkspaceId,
            request.OrganizationId,
            AuditLogRefTypes.Policy,
            Operations.UpdatePolicyStatements,
            current,
            change.To(current),
            currentUser.Id
        );
        await publisher.Publish(notification, cancellationToken);

        return new PolicyVm(policy);
    }
}