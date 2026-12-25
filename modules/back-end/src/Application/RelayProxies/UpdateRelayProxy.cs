using Domain.RelayProxies;

namespace Application.RelayProxies;

public class UpdateRelayProxyPayload : RelayProxyBase
{
    public AutoAgent[] AutoAgents { get; set; } = [];
}

public class UpdateRelayProxy(Guid organizationId, Guid id, UpdateRelayProxyPayload payload)
    : RelayProxyBase(payload), IRequest<bool>
{
    public Guid OrganizationId { get; } = organizationId;

    public Guid Id { get; } = id;

    public AutoAgent[] AutoAgents { get; } = payload.AutoAgents;
}

public class UpdateRelayProxyValidator : AbstractValidator<UpdateRelayProxy>
{
    public UpdateRelayProxyValidator()
    {
        Include(new RelayProxyBaseValidator());
    }
}

public class UpdateRelayProxyHandler(IRelayProxyService service, RelayProxyPermissionGuard permissionGuard)
    : IRequestHandler<UpdateRelayProxy, bool>
{
    public async ValueTask<bool> Handle(UpdateRelayProxy request, CancellationToken cancellationToken)
    {
        var relayProxy = await service.GetAsync(request.OrganizationId, request.Id);

        await permissionGuard.EnsureScopesAllowedAsync(request.OrganizationId, request);

        relayProxy.Update(
            request.Name,
            request.Description,
            request.IsAllEnvs,
            request.Scopes,
            request.Agents,
            request.AutoAgents
        );

        await service.UpdateAsync(relayProxy);

        return true;
    }
}