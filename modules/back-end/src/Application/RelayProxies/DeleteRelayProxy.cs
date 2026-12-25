namespace Application.RelayProxies;

public class DeleteRelayProxy : IRequest<bool>
{
    public Guid OrganizationId { get; set; }

    public Guid Id { get; set; }
}

public class DeleteRelayProxyHandler(IRelayProxyService service) : IRequestHandler<DeleteRelayProxy, bool>
{
    public async ValueTask<bool> Handle(DeleteRelayProxy request, CancellationToken cancellationToken)
    {
        await service.DeleteAsync(request.OrganizationId, request.Id);

        return true;
    }
}