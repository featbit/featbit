using Application.Bases.Exceptions;

namespace Application.RelayProxies;

public class RelayProxyPermissionGuard(IProjectService projectService)
{
    public async Task<HashSet<Guid>> GetEnvIdsAsync(Guid organizationId)
    {
        var projects = await projectService.GetListAsync(organizationId);
        return projects.SelectMany(p => p.Environments).Select(env => env.Id).ToHashSet();
    }

    public async Task EnsureScopesAllowedAsync(Guid organizationId, RelayProxyBase request)
    {
        if (request.IsAllEnvs)
        {
            return;
        }

        var envIds = await GetEnvIdsAsync(organizationId);
        if (request.Scopes.Any(scope => !envIds.Contains(Guid.Parse(scope))))
        {
            throw new ForbiddenException();
        }
    }
}
