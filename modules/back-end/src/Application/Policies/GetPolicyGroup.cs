using Application.Bases.Models;

namespace Application.Policies;

public class GetPolicyGroup : IRequest<PagedResult<PolicyGroup>>
{
    public Guid OrganizationId { get; set; }

    public Guid PolicyId { get; set; }

    public PolicyGroupFilter Filter { get; set; }
}

public class GetPolicyGroupHandler(IPolicyService service, IamPermissionGuard guard)
    : IRequestHandler<GetPolicyGroup, PagedResult<PolicyGroup>>
{
    public async ValueTask<PagedResult<PolicyGroup>> Handle(GetPolicyGroup request, CancellationToken cancellationToken)
    {
        // Allow system-managed policies and policies owned by the current organization.
        await guard.EnsurePolicyAccessibleAsync(request.OrganizationId, request.PolicyId);

        var groups =
            await service.GetGroupsAsync(request.OrganizationId, request.PolicyId, request.Filter);

        return groups;
    }
}