using Application.AuditLogs;
using Application.Users;
using Domain.AuditLogs;
using Application.Bases;

namespace Application.Policies;

public class UpdatePolicySetting : IRequest<PolicyVm>
{
    public Guid WorkspaceId { get; set; }

    public Guid OrganizationId { get; set; }

    /// <summary>
    /// The ID of the policy to update. Retrieved from the URL path.
    /// </summary>
    public Guid PolicyId { get; set; }

    /// <summary>
    /// The new name for the policy.
    /// </summary>
    public string Name { get; set; }

    /// <summary>
    /// The new description for the policy.
    /// </summary>
    public string Description { get; set; }
}

public class UpdatePolicySettingValidator : AbstractValidator<UpdatePolicySetting>
{
    public UpdatePolicySettingValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithErrorCode(ErrorCodes.Required("name"));
    }
}

public class UpdatePolicySettingHandler(
    IPolicyService service,
    IPublisher publisher,
    ICurrentUser currentUser)
    : IRequestHandler<UpdatePolicySetting, PolicyVm>
{
    public async ValueTask<PolicyVm> Handle(UpdatePolicySetting request, CancellationToken cancellationToken)
    {
        var policy = await service.GetAsync(request.OrganizationId, request.PolicyId);

        // Only customer-managed policies in the current organization can be changed.
        IamPermissionGuard.EnsurePolicyEditable(policy);

        var previous = await service.GetAuditSnapshotAsync(policy);
        var change = new DataChange(previous);

        policy.UpdateSetting(request.Name, request.Description);

        await service.UpdateAsync(policy);

        var current = await service.GetAuditSnapshotAsync(policy);
        var notification = new OnIamResourceChanged(
            request.WorkspaceId,
            request.OrganizationId,
            AuditLogRefTypes.Policy,
            Operations.UpdatePolicySetting,
            current,
            change.To(current),
            currentUser.Id
        );
        await publisher.Publish(notification, cancellationToken);

        return new PolicyVm(policy);
    }
}