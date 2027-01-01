using Application.Bases.Exceptions;
using Domain.AuditLogs;
using Domain.Policies;
using Domain.Resources;

namespace Application.AuditLogs;

public class AuditLogAccessGuard(IEnvironmentService envService)
{
    /// <summary>
    /// Throws if the caller may not run the query.
    /// </summary>
    /// <returns>The project whose release metric logs the query returns, or null if it returns none.</returns>
    public async Task<Guid?> EnsureQueryAllowedAsync(QueryAuditLogs request)
    {
        var filter = request.Filter;
        string[] allowedRefTypes = filter.Scope switch
        {
            AuditLogScopes.Environment => AuditLogRefTypes.EnvironmentTypes,
            AuditLogScopes.Organization => [AuditLogRefTypes.Member, AuditLogRefTypes.Group, AuditLogRefTypes.Policy],
            _ => throw new ForbiddenException()
        };

        if (filter.RefTypes.Any(type => !allowedRefTypes.Contains(type)))
        {
            throw new ForbiddenException();
        }

        switch (filter.Scope)
        {
            case AuditLogScopes.Environment:
                return await CheckEnvironmentAccess();
            case AuditLogScopes.Organization:
                CheckOrganizationAccess();
                return null;
            default:
                throw new ForbiddenException();
        }

        async Task<Guid?> CheckEnvironmentAccess()
        {
            var environment = await envService.GetResourceDescriptorAsync(filter.ScopeId);
            if (environment == null || environment.Organization.Id != request.OrganizationId)
            {
                throw new ForbiddenException();
            }

            var environmentRn = RN.ForEnv(environment.Project.Key, environment.Environment.Key);
            if (!PolicyHelper.IsAllowed(request.Permissions, environmentRn, Permissions.CanAccessEnv))
            {
                throw new ForbiddenException();
            }

            var metricsRequested = filter.RefTypes.Contains(AuditLogRefTypes.ReleaseMetric);
            if (filter.RefTypes.Length > 0 && !metricsRequested)
            {
                return null;
            }

            // A release metric belongs to the project, so its logs also need access to the project.
            var projectRn = RN.ForProject(environment.Project.Key);
            var canAccessProject = PolicyHelper.IsAllowed(request.Permissions, projectRn, Permissions.CanAccessProject);
            if (metricsRequested && !canAccessProject)
            {
                throw new ForbiddenException();
            }

            // Without refTypes the logs are left out instead, because access tokens with access to only the
            // environment already use such requests.
            return canAccessProject ? environment.Project.Id : null;
        }

        void CheckOrganizationAccess()
        {
            var scopeMatch = filter.ScopeId == request.OrganizationId;
            // Organization-level audit logs currently only cover IAM operations, so reuse CanManageIAM
            // until audit log read permissions are defined for additional operation types.
            var canManageIam =
                PolicyHelper.IsAllowed(request.Permissions, RN.ForIam(), Permissions.CanManageIAM);

            if (!scopeMatch || !canManageIam)
            {
                throw new ForbiddenException();
            }
        }
    }
}
