using Application.Policies;
using Application.AuditLogs;
using Domain.AuditLogs;
using Application.Bases;
using Application.Users;
using Domain.Organizations;
using Domain.Users;

namespace Application.Members;

public class AddMemberPayload
{
    /// <summary>
    /// The email of the user to be added to the organization.
    /// </summary>
    public string Email { get; set; }

    /// <summary>
    /// The IDs of the initial policies to assign to the user.
    /// </summary>
    public ICollection<Guid> PolicyIds { get; set; } = [];

    /// <summary>
    /// The IDs of the initial groups to assign to the user.
    /// </summary>
    public ICollection<Guid> GroupIds { get; set; } = [];
}

public class AddMember : AddMemberPayload, IRequest<AddMemberResult>
{
    public Guid WorkspaceId { get; set; }

    public Guid OrganizationId { get; set; }

    public AddMember(Guid workspaceId, Guid organizationId, AddMemberPayload payload)
    {
        WorkspaceId = workspaceId;
        OrganizationId = organizationId;
        Email = payload.Email;
        PolicyIds = payload.PolicyIds;
        GroupIds = payload.GroupIds;
    }
}

public class AddMemberValidator : AbstractValidator<AddMember>
{
    public AddMemberValidator()
    {
        RuleFor(x => x.Email)
            .NotEmpty().WithErrorCode(ErrorCodes.Required("email"))
            .EmailAddress().WithErrorCode(ErrorCodes.Invalid("email"));
    }
}

public class AddMemberHandler(
    IWorkspaceService workspaceService,
    IOrganizationService organizationService,
    IamPermissionGuard guard,
    IUserService userService,
    IIdentityService identityService,
    ICurrentUser currentUser,
    IMemberService memberService,
    IPublisher publisher)
    : IRequestHandler<AddMember, AddMemberResult>
{
    public async ValueTask<AddMemberResult> Handle(AddMember request, CancellationToken cancellationToken)
    {
        // if no policies or groups are specified, use the organization's default permissions
        if (request.PolicyIds.Count == 0 && request.GroupIds.Count == 0)
        {
            var organization = await organizationService.GetAsync(request.OrganizationId);
            request.PolicyIds = organization.DefaultPermissions.PolicyIds;
            request.GroupIds = organization.DefaultPermissions.GroupIds;
        }

        // Verify that all selected groups and policies are available in this organization.
        await guard.EnsureAssignmentsAllowedAsync(request.OrganizationId, request.PolicyIds, request.GroupIds);

        var email = request.Email;
        string initialPassword = null;

        var user = await userService.FindOneAsync(x => x.Email == email);
        if (user == null)
        {
            initialPassword = PasswordGenerator.New(email);
            var result = await identityService.RegisterByEmailAsync(email, initialPassword, UserOrigin.Local);
            user = result.User;
        }

        var userId = user.Id;
        await workspaceService.AddUserIfNotExistsAsync(request.WorkspaceId, userId);

        var organizationUser = new OrganizationUser(request.OrganizationId, userId, currentUser.Id);
        var added = await organizationService.AddUserAsync(
            organizationUser,
            request.PolicyIds,
            request.GroupIds
        );

        var current = await memberService.GetAuditSnapshotAsync(userId, request.OrganizationId);
        var change = new DataChange(added ? null : current);
        var notification = new OnIamResourceChanged(
            request.WorkspaceId,
            request.OrganizationId,
            AuditLogRefTypes.Member,
            Operations.AddMember,
            current,
            change.To(current),
            currentUser.Id
        );
        await publisher.Publish(notification, cancellationToken);
        return new AddMemberResult { InitialPassword = initialPassword };
    }
}