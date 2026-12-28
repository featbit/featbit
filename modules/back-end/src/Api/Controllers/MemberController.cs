using Api.Authentication;
using Application.Bases.Models;
using Application.Members;
using Application.Policies;
using Domain.Policies;

namespace Api.Controllers;

[Route("api/v{version:apiVersion}/members")]
[Authorize(Permissions.CanManageIAM)]
public class MemberController : ApiControllerBase
{
    /// <summary>
    /// Get a member user
    /// </summary>
    /// <remarks>
    /// Get a single member user by ID.
    /// </remarks>
    [OpenApi]
    [HttpGet("{memberId:guid}")]
    public async Task<ApiResponse<MemberVm>> GetAsync(Guid memberId)
    {
        var request = new GetMember
        {
            OrganizationId = OrgId,
            MemberId = memberId
        };

        var member = await Mediator.Send(request);
        return Ok(member);
    }

    /// <summary>
    /// Add a member user to the organization
    /// </summary>
    /// <remarks>
    /// Adds an existing account to this organization. If the email is not registered, a new local account is
    /// created and its initial password is returned once. Existing accounts return a null initial password.
    ///
    /// If neither <c>policyIds</c> nor <c>groupIds</c> are provided, the organization's default permissions
    /// are applied to the new member.
    /// </remarks>
    [OpenApi]
    [HttpPost("add")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ApiResponse<AddMemberResult>> AddMemberAsync([FromBody] AddMemberPayload payload)
    {
        var request = new AddMember(WorkspaceId, OrgId, payload);

        var result = await Mediator.Send(request);
        return Ok(result);
    }

    [HttpPost("{memberId:guid}/reset-password")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ApiResponse<ResetMemberPasswordResult>> ResetPasswordAsync(Guid memberId)
    {
        var request = new ResetMemberPassword
        {
            WorkspaceId = WorkspaceId,
            OrganizationId = OrgId,
            MemberId = memberId,
            IpAddress = Request.ClientIpAddress()
        };

        var result = await Mediator.Send(request);
        return Ok(result);
    }

    /// <summary>
    /// Remove a member user from organization
    /// </summary>
    /// <remarks>
    /// Remove a member user from the current organization.
    /// </remarks>
    [OpenApi]
    [HttpDelete("remove-from-org/{memberId:guid}")]
    public async Task<ApiResponse<bool>> RemoveFromOrganizationAsync(Guid memberId)
    {
        var request = new RemoveFromOrganization
        {
            WorkspaceId = WorkspaceId,
            OrganizationId = OrgId,
            MemberId = memberId
        };

        var success = await Mediator.Send(request);
        return Ok(success);
    }

    /// <summary>
    /// Remove a member user from the workspace
    /// </summary>
    /// <remarks>
    /// Remove a member user from the workspace.
    /// </remarks>
    [OpenApi]
    [HttpDelete("remove-from-workspace/{memberId:guid}")]
    public async Task<ApiResponse<bool>> RemoveFromWorkspaceAsync(Guid memberId)
    {
        var request = new RemoveFromWorkspace
        {
            WorkspaceId = WorkspaceId,
            MemberId = memberId
        };

        var success = await Mediator.Send(request);
        return Ok(success);
    }

    /// <summary>
    /// Get member user list of current organization
    /// </summary>
    /// <remarks>
    /// Get the list of all member users within the current organization.
    /// </remarks>
    [OpenApi]
    [HttpGet]
    public async Task<ApiResponse<PagedResult<MemberVm>>> GetListAsync([FromQuery] MemberFilter filter)
    {
        var request = new GetMemberList
        {
            OrganizationId = OrgId,
            Filter = filter
        };

        var members = await Mediator.Send(request);
        return Ok(members);
    }

    /// <summary>
    /// Get all groups of the member user
    /// </summary>
    /// <remarks>
    /// Get the list of all groups of the member user within the current organization.
    /// </remarks>
    [OpenApi]
    [HttpGet("{memberId:guid}/groups")]
    public async Task<ApiResponse<PagedResult<MemberGroupVm>>> GetGroupsAsync(
        Guid memberId,
        [FromQuery] MemberGroupFilter filter)
    {
        var request = new GetMemberGroup
        {
            OrganizationId = OrgId,
            MemberId = memberId,
            Filter = filter
        };

        var groups = await Mediator.Send(request);
        return Ok(groups);
    }

    /// <summary>
    /// Get all policies of the member user
    /// </summary>
    /// <remarks>
    /// Get the list of all direct and inherited policies of the member user within the current organization.
    /// </remarks>
    [OpenApi]
    [HttpGet("{memberId:guid}/policies")]
    public async Task<ApiResponse<IEnumerable<PolicyVm>>> GetPoliciesAsync(Guid memberId)
    {
        var request = new GetMemberPolicy
        {
            OrganizationId = OrgId,
            MemberId = memberId
        };

        var vms = await Mediator.Send(request);
        return Ok(vms);
    }

    /// <summary>
    /// Get all assigned permission rules of the member user
    /// </summary>
    /// <remarks>
    /// Gets permission rules from direct and inherited policies, including every assignment source.
    /// </remarks>
    [OpenApi]
    [HttpGet("{memberId:guid}/permissions")]
    public async Task<ApiResponse<IReadOnlyCollection<MemberPermissionVm>>> GetPermissionsAsync(Guid memberId)
    {
        var request = new GetMemberPermissions
        {
            OrganizationId = OrgId,
            MemberId = memberId
        };

        var permissions = await Mediator.Send(request);
        return Ok(permissions);
    }

    /// <summary>
    /// Evaluate a member user's access to a resource
    /// </summary>
    /// <remarks>
    /// Evaluates one concrete resource and action using the same wildcard and deny precedence rules as request authorization.
    /// </remarks>
    [OpenApi]
    [HttpPost("{memberId:guid}/permissions/evaluate")]
    public async Task<ApiResponse<MemberPermissionEvaluationVm>> EvaluatePermissionAsync(
        Guid memberId,
        [FromBody] EvaluateMemberPermissionPayload payload)
    {
        var request = new EvaluateMemberPermission
        {
            OrganizationId = OrgId,
            MemberId = memberId,
            Resource = payload.Resource,
            Action = payload.Action
        };

        var evaluation = await Mediator.Send(request);
        return Ok(evaluation);
    }

    /// <summary>
    /// Get all direct policies of the member user
    /// </summary>
    /// <remarks>
    /// Get the list of all direct policies of the member user within the current organization.
    /// </remarks>
    [OpenApi]
    [HttpGet("{memberId:guid}/direct-policies")]
    public async Task<ApiResponse<PagedResult<MemberPolicyVm>>> GetDirectPoliciesAsync(
        Guid memberId,
        [FromQuery] MemberPolicyFilter filter)
    {
        var request = new GetDirectPolicies
        {
            OrganizationId = OrgId,
            MemberId = memberId,
            Filter = filter
        };

        var policies = await Mediator.Send(request);
        return Ok(policies);
    }

    /// <summary>
    /// Get all inherited policies of the member user
    /// </summary>
    /// <remarks>
    /// Get the list of all inherited policies of the member user within the current organization.
    /// </remarks>
    [OpenApi]
    [HttpGet("{memberId:guid}/inherited-policies")]
    public async Task<ApiResponse<PagedResult<InheritedMemberPolicy>>> GetInheritedPoliciesAsync(
        Guid memberId,
        [FromQuery] InheritedMemberPolicyFilter filter)
    {
        var request = new GetInheritedPolicies
        {
            OrganizationId = OrgId,
            MemberId = memberId,
            Filter = filter
        };

        var policies = await Mediator.Send(request);
        return Ok(policies);
    }

    /// <summary>
    /// Add a policy to a member user
    /// </summary>
    [OpenApi]
    [HttpPut("{memberId:guid}/add-policy/{policyId:guid}")]
    public async Task<ApiResponse<bool>> AddPolicyAsync(Guid memberId, Guid policyId)
    {
        var request = new AddMemberPolicy
        {
            WorkspaceId = WorkspaceId,
            OrganizationId = OrgId,
            MemberId = memberId,
            PolicyId = policyId
        };

        var success = await Mediator.Send(request);
        return Ok(success);
    }

    /// <summary>
    /// Remove a policy from a member user
    /// </summary>
    [OpenApi]
    [HttpPut("{memberId:guid}/remove-policy/{policyId:guid}")]
    public async Task<ApiResponse<bool>> RemovePolicyAsync(Guid memberId, Guid policyId)
    {
        var request = new RemoveMemberPolicy
        {
            WorkspaceId = WorkspaceId,
            OrganizationId = OrgId,
            MemberId = memberId,
            PolicyId = policyId
        };

        var success = await Mediator.Send(request);
        return Ok(success);
    }
}
