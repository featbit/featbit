namespace Application.Groups;

public class GetGroup : IRequest<GroupVm>
{
    public Guid OrganizationId { get; set; }

    public Guid Id { get; set; }
}

public class GetGroupHandler(IGroupService service)
    : IRequestHandler<GetGroup, GroupVm>
{
    public async ValueTask<GroupVm> Handle(GetGroup request, CancellationToken cancellationToken)
    {
        var group = await service.GetAsync(request.OrganizationId, request.Id);

        return new GroupVm(group);
    }
}