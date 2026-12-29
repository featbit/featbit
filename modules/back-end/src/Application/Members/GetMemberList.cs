using Application.Bases.Models;

namespace Application.Members;

public class GetMemberList : PagedRequest, IRequest<PagedResult<MemberVm>>
{
    public Guid OrganizationId { get; set; }

    public MemberFilter Filter { get; set; }
}

public class GetMemberListHandler(IMemberService service) : IRequestHandler<GetMemberList, PagedResult<MemberVm>>
{
    public async ValueTask<PagedResult<MemberVm>> Handle(GetMemberList request, CancellationToken cancellationToken)
    {
        var members = await service.GetListAsync(request.OrganizationId, request.Filter);
        return members.Select(member => new MemberVm(member));
    }
}