using Application.Bases.Models;

namespace Application.Policies;

public class GetPolicyMember : IRequest<PagedResult<PolicyMember>>
{
    public Guid OrganizationId { get; set; }

    public Guid PolicyId { get; set; }

    public PolicyMemberFilter Filter { get; set; }
}

public class GetPolicyMemberHandler(IPolicyService service, IamPermissionGuard guard)
    : IRequestHandler<GetPolicyMember, PagedResult<PolicyMember>>
{
    public async ValueTask<PagedResult<PolicyMember>> Handle(GetPolicyMember request, CancellationToken cancellationToken)
    {
        // Allow system-managed policies and policies owned by the current organization.
        await guard.EnsurePolicyAccessibleAsync(request.OrganizationId, request.PolicyId);

        var members = await service.GetMembersAsync(request.OrganizationId, request.PolicyId, request.Filter);
        return members;
    }
}