using Domain.RelayProxies;

namespace Application.RelayProxies;

public class CreateRelayProxyPayload : RelayProxyBase
{
}

public class CreateRelayProxy(Guid organizationId, CreateRelayProxyPayload payload)
    : RelayProxyBase(payload), IRequest<RelayProxy>
{
    public Guid OrganizationId { get; } = organizationId;

    public RelayProxy AsRelayProxy()
    {
        return new RelayProxy(OrganizationId, Name, Description, IsAllEnvs, Scopes, Agents);
    }
}

public class CreateRelayProxyValidator : AbstractValidator<CreateRelayProxy>
{
    public CreateRelayProxyValidator()
    {
        Include(new RelayProxyBaseValidator());
    }
}

public class CreateRelayProxyHandler(IRelayProxyService service, RelayProxyPermissionGuard permissionGuard)
    : IRequestHandler<CreateRelayProxy, RelayProxy>
{
    public async ValueTask<RelayProxy> Handle(CreateRelayProxy request, CancellationToken cancellationToken)
    {
        await permissionGuard.EnsureScopesAllowedAsync(request.OrganizationId, request);

        var relayProxy = request.AsRelayProxy();
        await service.AddOneAsync(relayProxy);

        return relayProxy;
    }
}