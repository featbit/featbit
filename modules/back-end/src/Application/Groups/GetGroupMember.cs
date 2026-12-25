using Application.Policies;
using Application.Bases.Models;

namespace Application.Groups;

public class GetGroupMember : IRequest<PagedResult<GroupMemberVm>>
{
    public Guid OrganizationId { get; set; }

    public Guid GroupId { get; set; }

    public GroupMemberFilter Filter { get; set; }
}

public class GetGroupMemberHandler(IGroupService service, IamPermissionGuard guard)
    : IRequestHandler<GetGroupMember, PagedResult<GroupMemberVm>>
{
    public async ValueTask<PagedResult<GroupMemberVm>> Handle(GetGroupMember request, CancellationToken cancellationToken)
    {
        // Verify that the group belongs to the current organization.
        await guard.EnsureGroupAccessibleAsync(request.OrganizationId, request.GroupId);

        var members =
            await service.GetMembersAsync(request.OrganizationId, request.GroupId, request.Filter);

        return members;
    }
}