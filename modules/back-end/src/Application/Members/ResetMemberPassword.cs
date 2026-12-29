using Application.AuditLogs;
using Application.Bases;
using Application.Bases.Exceptions;
using Application.Users;
using Domain.AuditLogs;
using Domain.Policies;
using Domain.Resources;
using Domain.Users;
using Microsoft.Extensions.Configuration;

namespace Application.Members;

public class ResetMemberPassword : IRequest<ResetMemberPasswordResult>
{
    public Guid WorkspaceId { get; set; }

    public Guid OrganizationId { get; set; }

    public Guid MemberId { get; set; }

    public string IpAddress { get; set; }
}

public class ResetMemberPasswordResult
{
    public string Password { get; init; }
}

public class ResetMemberPasswordHandler(
    IConfiguration configuration,
    ICurrentUser currentUser,
    IOrganizationService organizationService,
    IMemberService memberService,
    IUserService userService,
    IIdentityService identityService,
    IRefreshTokenService refreshTokenService,
    IPublisher publisher) : IRequestHandler<ResetMemberPassword, ResetMemberPasswordResult>
{
    public async ValueTask<ResetMemberPasswordResult> Handle(ResetMemberPassword request, CancellationToken cancellationToken)
    {
        // Admin password reset is not yet supported in SaaS mode.
        if (configuration.IsSaasHosting())
        {
            throw new FeatureNotImplementedException();
        }

        // Users change their own password through their profile.
        if (request.MemberId == currentUser.Id)
        {
            throw new ForbiddenException();
        }

        // Reuse the member's organizations in this workspace for authorization and auditing.
        var organizations = await organizationService.GetUserOrganizationsAsync(request.WorkspaceId, request.MemberId);

        // The target must belong to the organization where the reset was requested.
        if (organizations.All(x => x.Id != request.OrganizationId))
        {
            throw new ForbiddenException();
        }

        // External accounts manage their credentials through their identity provider.
        var user = await userService.GetAsync(request.MemberId);
        if (user.Origin != UserOrigin.Local)
        {
            throw new BusinessException(ErrorCodes.ExternalUserCannotChangePassword);
        }

        // The password belongs to the account. Only reset accounts exclusive to this workspace.
        var workspaces = await userService.GetWorkspacesAsync(user.Id);
        if (workspaces.Count == 0 || workspaces.Any(x => x.Id != request.WorkspaceId))
        {
            throw new ForbiddenException();
        }

        // All organizations share the same password, so check every one before changing it.
        foreach (var organization in organizations)
        {
            await EnsureResetAllowedAsync(organization.Id, request);
        }

        // The identity service stores the hash and clears any legacy initial password.
        var password = PasswordGenerator.New();
        await identityService.ResetPasswordAsync(user, password);

        // Prevent existing sessions from renewing their access tokens.
        await refreshTokenService.RevokeAllAsync(user.Id, request.IpAddress);

        // Record the reset time without including the password or its hash in the audit snapshots.
        var profile = new ProfileAuditSnapshot(user.Id, user.Name, $"member/{user.Email}", user.Email);
        var change = new DataChange(profile).To(new
        {
            profile.Id, profile.Name, profile.Rn, profile.Email, PasswordResetAt = user.UpdatedAt
        });

        // Make the reset visible in each affected organization's audit log.
        var member = string.IsNullOrWhiteSpace(user.Name) || user.Name == user.Email
            ? user.Email
            : $"{user.Name} ({user.Email})";
        var comment = $"Reset the password for {member}.";
        foreach (var organization in organizations)
        {
            var notification = new OnIamResourceChanged(
                request.WorkspaceId,
                organization.Id,
                AuditLogRefTypes.Member,
                Operations.ResetMemberPassword,
                profile,
                change,
                currentUser.Id,
                comment
            );

            await publisher.Publish(notification, cancellationToken);
        }

        // The caller can see the generated password only in this response.
        return new ResetMemberPasswordResult { Password = password };
    }

    private async Task EnsureResetAllowedAsync(Guid organizationId, ResetMemberPassword request)
    {
        // The API already checks the operator's membership and CanManageIAM in the current organization.
        var current = organizationId == request.OrganizationId;
        if (!current && !await organizationService.ContainsUserAsync(organizationId, currentUser.Id))
        {
            throw new ForbiddenException();
        }

        // Include both direct and group-inherited policies.
        var policies = (await memberService.GetPoliciesAsync(organizationId, request.MemberId)).ToArray();

        // Owners must change their own password, even if they are also Administrators.
        if (policies.Any(x => x.Id == BuiltInPolicy.Owner))
        {
            throw new ForbiddenException();
        }

        // For ordinary members in the current organization, the API checks are sufficient.
        var admin = policies.Any(x => x.Id == BuiltInPolicy.Admin);
        if (current && !admin)
        {
            return;
        }

        // Only an Owner of this organization can reset an Administrator's password.
        var operatorPolicies = (await memberService.GetPoliciesAsync(organizationId, currentUser.Id)).ToArray();
        if (admin && operatorPolicies.All(x => x.Id != BuiltInPolicy.Owner))
        {
            throw new ForbiddenException();
        }

        // Check effective IAM access in every other organization, including explicit denies.
        var operatorStatements = operatorPolicies.SelectMany(x => x.Statements).ToArray();
        if (!current && !PolicyHelper.IsAllowed(operatorStatements, RN.ForIam(), Permissions.CanManageIAM))
        {
            throw new ForbiddenException();
        }
    }
}
