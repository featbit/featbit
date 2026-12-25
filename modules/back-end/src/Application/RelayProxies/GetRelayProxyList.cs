using Application.Bases.Models;

namespace Application.RelayProxies;

public class GetRelayProxyList : IRequest<PagedResult<RelayProxyVm>>
{
    public Guid OrganizationId { get; set; }

    public RelayProxyFilter Filter { get; set; }
}

public class GetRelayProxyListHandler(IRelayProxyService service, IEnvironmentService envService)
    : IRequestHandler<GetRelayProxyList, PagedResult<RelayProxyVm>>
{
    public async ValueTask<PagedResult<RelayProxyVm>> Handle(GetRelayProxyList request, CancellationToken cancellationToken)
    {
        var rps =
            await service.GetListAsync(request.OrganizationId, request.Filter);

        var rpVms = rps.Select(proxy => new RelayProxyVm(proxy));

        var envIds = rpVms.Items.Where(rp => !rp.IsAllEnvs)
            .SelectMany(rp => rp.Scopes)
            .Select(Guid.Parse)
            .Distinct()
            .ToArray();

        var serves = await envService.GetServesAsync(request.OrganizationId, envIds);
        foreach (var rp in rpVms.Items)
        {
            var ids = rp.IsAllEnvs
                ? []
                : rp.Scopes.Select(Guid.Parse).Where(serves.ContainsKey).Distinct().ToArray();

            rp.Scopes = ids.Select(id => id.ToString()).ToArray();
            rp.Serves = ids.Select(id => $"{id},{serves[id]}").ToArray();
        }

        return rpVms;
    }
}
