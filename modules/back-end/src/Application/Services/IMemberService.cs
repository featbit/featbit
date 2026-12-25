#nullable enable

using Domain.AuditLogs;
using Application.Bases.Models;
using Application.Members;
using Domain.Members;
using Domain.Policies;

namespace Application.Services;

public interface IMemberService
{
    Task<MemberAuditSnapshot?> GetAuditSnapshotAsync(Guid id, Guid organizationId);

    Task<MemberAuditSnapshot?> GetWorkspaceAuditSnapshotAsync(Guid id, Guid workspaceId);

    Task<Member> GetAsync(Guid organizationId, Guid memberId);

    Task<ICollection<Member>> GetListAsync(Guid organizationId, Guid[] ids);

    Task DeleteAsync(Guid organizationId, Guid memberId);

    Task<PagedResult<Member>> GetListAsync(Guid organizationId, MemberFilter filter);

    Task<PagedResult<Member>> GetLookupListAsync(Guid organizationId, MemberFilter filter);

    Task<List<MemberGroup>> GetGroupsAsync(Guid organizationId, IEnumerable<Guid> memberIds);

    Task<PagedResult<MemberGroup>> GetGroupsAsync(Guid organizationId, Guid memberId, MemberGroupFilter filter);

    Task<IEnumerable<Policy>> GetPoliciesAsync(Guid organizationId, Guid memberId);

    Task<IReadOnlyCollection<MemberPermissionPolicyAssignment>> GetPermissionAssignmentsAsync(
        Guid organizationId,
        Guid memberId
    );

    Task<PolicyStatement[]> GetPermissionsAsync(Guid organizationId, Guid memberId);

    Task<PagedResult<MemberPolicyVm>> GetDirectPoliciesAsync(Guid organizationId, Guid memberId, MemberPolicyFilter filter);

    Task<PagedResult<InheritedMemberPolicy>> GetInheritedPoliciesAsync(Guid organizationId, Guid memberId, InheritedMemberPolicyFilter filter);

    Task AddPolicyAsync(MemberPolicy policy);

    Task RemovePolicyAsync(Guid organizationId, Guid memberId, Guid policyId);
}
