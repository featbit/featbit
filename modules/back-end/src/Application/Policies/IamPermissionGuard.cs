using Application.Bases;
using Application.Bases.Exceptions;
using Domain.Policies;

namespace Application.Policies;

public class IamPermissionGuard(
    IPolicyService policyService,
    IGroupService groupService,
    IOrganizationService organizationService)
{
    public static void EnsurePolicyEditable(Policy policy)
    {
        if (policy.Type == PolicyTypes.SysManaged)
        {
            throw new BusinessException(ErrorCodes.CannotModifySysManagedPolicy);
        }
    }

    public async Task EnsurePolicyNotDefaultAsync(Guid organizationId, Guid policyId)
    {
        var organization = await organizationService.GetAsync(organizationId);
        if (organization.DefaultPermissions.PolicyIds.Contains(policyId))
        {
            throw new BusinessException(ErrorCodes.PolicyIsDefault);
        }
    }

    public async Task EnsureGroupNotDefaultAsync(Guid organizationId, Guid groupId)
    {
        var organization = await organizationService.GetAsync(organizationId);
        if (organization.DefaultPermissions.GroupIds.Contains(groupId))
        {
            throw new BusinessException(ErrorCodes.GroupIsDefault);
        }
    }

    public async Task EnsurePolicyAccessibleAsync(Guid organizationId, Guid id)
    {
        if (!await policyService.AnyAsync(x =>
                x.Id == id && (x.OrganizationId == organizationId || x.Type == PolicyTypes.SysManaged)))
        {
            throw new ForbiddenException();
        }
    }

    public async Task EnsureGroupAccessibleAsync(Guid organizationId, Guid id)
    {
        if (!await groupService.AnyAsync(x => x.Id == id && x.OrganizationId == organizationId))
        {
            throw new ForbiddenException();
        }
    }

    public async Task EnsureMemberInOrganizationAsync(Guid organizationId, Guid memberId)
    {
        if (!await organizationService.ContainsUserAsync(organizationId, memberId))
        {
            throw new ForbiddenException();
        }
    }

    public async Task EnsureMemberPolicyChangeAllowedAsync(Guid organizationId, Guid memberId, Guid policyId)
    {
        await EnsureMemberInOrganizationAsync(organizationId, memberId);
        await EnsurePolicyAccessibleAsync(organizationId, policyId);
    }

    public async Task EnsureAssignmentsAllowedAsync(
        Guid organizationId,
        ICollection<Guid> policyIds,
        ICollection<Guid> groupIds)
    {
        var policies = policyIds.Distinct().ToArray();
        if (policies.Length > 0 && await policyService.CountAsync(x =>
                policies.Contains(x.Id) && (x.OrganizationId == organizationId || x.Type == PolicyTypes.SysManaged))
            != policies.Length)
        {
            throw new ForbiddenException();
        }

        var groups = groupIds.Distinct().ToArray();
        if (groups.Length > 0 && await groupService.CountAsync(x =>
                groups.Contains(x.Id) && x.OrganizationId == organizationId) != groups.Length)
        {
            throw new ForbiddenException();
        }
    }
}
