using Application.Bases.Exceptions;
using Domain.Segments;

namespace Application.RelayProxies;

public class SyncToAgent : RpAgentBase, IRequest<SyncResult>
{
    public Guid OrganizationId { get; set; }

    public Guid WorkspaceId { get; set; }

    public Guid RelayProxyId { get; set; }

    public string AgentId { get; set; }
}

public class SyncToAgentValidator : AbstractValidator<SyncToAgent>
{
    public SyncToAgentValidator()
    {
        Include(new RpAgentBaseValidator());
    }
}

public class SyncToAgentHandler(
    IRelayProxyService relayProxyService,
    RelayProxyPermissionGuard permissionGuard,
    IEnvironmentService envService,
    IEnvironmentAppService envAppService,
    IFeatureFlagService featureFlagService,
    IAgentService agentService)
    : IRequestHandler<SyncToAgent, SyncResult>
{
    public async ValueTask<SyncResult> Handle(SyncToAgent request, CancellationToken cancellationToken)
    {
        var relayProxy = await relayProxyService.GetAsync(request.OrganizationId, request.RelayProxyId);

        var agent = relayProxy.Agents.FirstOrDefault(agent => agent.Id == request.AgentId);
        if (agent == null)
        {
            throw new BusinessException("Inconsistent relay proxy data");
        }

        var organizationEnvIds = await permissionGuard.GetEnvIdsAsync(request.OrganizationId);
        var envIds = relayProxy.IsAllEnvs
            ? organizationEnvIds.ToArray()
            : relayProxy.Scopes.Select(Guid.Parse).Intersect(organizationEnvIds).ToArray();

        if (envIds.Length == 0)
        {
            return SyncResult.Fail("No environments available to sync.");
        }

        try
        {
            var syncResult = await PerformSyncAsync();
            agent.Synced(syncResult.Serves, syncResult.DataVersion);

            await relayProxyService.UpdateAsync(relayProxy);

            return syncResult;
        }
        catch (Exception ex)
        {
            return SyncResult.Fail(ex.Message);
        }

        async Task<SyncResult> PerformSyncAsync()
        {
            var secrets = await envService.GetRpSecretsAsync(envIds);
            var flags = await featureFlagService.FindManyAsync(flag => envIds.Contains(flag.EnvId));

            var segments = new Dictionary<Guid, ICollection<Segment>>();
            foreach (var envId in envIds)
            {
                var envSegments = await envAppService.GetSegmentsAsync(request.WorkspaceId, envId);
                segments[envId] = envSegments;
            }

            var payload = new
            {
                eventType = "rp_full",
                items = envIds.Select(envId => new
                {
                    envId,
                    secrets = secrets.Where(secret => secret.EnvId == envId),
                    featureFlags = flags.Where(flag => flag.EnvId == envId),
                    segments = segments[envId]
                })
            };

            return await agentService.BootstrapAsync(request.Host, relayProxy.Key, payload);
        }
    }
}