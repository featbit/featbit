using Domain.EndUsers;

namespace Application.EndUsers;

public class GetEndUser : IRequest<EndUser>
{
    public Guid WorkspaceId { get; set; }

    public Guid EnvId { get; set; }

    public Guid Id { get; set; }
}

public class GetEndUserHandler : IRequestHandler<GetEndUser, EndUser>
{
    private readonly IEndUserService _service;

    public GetEndUserHandler(IEndUserService service)
    {
        _service = service;
    }

    public async ValueTask<EndUser> Handle(GetEndUser request, CancellationToken cancellationToken)
    {
        return await _service.GetAsync(request.WorkspaceId, request.EnvId, request.Id);
    }
}
