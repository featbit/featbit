using Application.Policies;
using Application.Bases.Models;

namespace Application.Groups;

public class GetGroupPolicy : IRequest<PagedResult<GroupPolicyVm>>
{
    public Guid OrganizationId { get; set; }

    public Guid GroupId { get; set; }

    public GroupPolicyFilter Filter { get; set; }
}

public class GetGroupPolicyHandler(IGroupService service, IamPermissionGuard guard)
    : IRequestHandler<GetGroupPolicy, PagedResult<GroupPolicyVm>>
{
    public async ValueTask<PagedResult<GroupPolicyVm>> Handle(GetGroupPolicy request, CancellationToken cancellationToken)
    {
        // Verify that the group belongs to the current organization.
        await guard.EnsureGroupAccessibleAsync(request.OrganizationId, request.GroupId);

        var policies =
            await service.GetPoliciesAsync(request.OrganizationId, request.GroupId, request.Filter);

        return policies;
    }
}