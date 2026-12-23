namespace Application.EndUsers;

public class DeleteEndUsers : IRequest<bool>
{
    public Guid EnvId { get; set; }

    public string[] KeyIds { get; set; }
}

public class DeleteEndUsersHandler(IEndUserService service) : IRequestHandler<DeleteEndUsers, bool>
{
    public async ValueTask<bool> Handle(DeleteEndUsers request, CancellationToken cancellationToken)
    {
        await service.DeleteManyAsync(request.EnvId, request.KeyIds);

        return true;
    }
}
