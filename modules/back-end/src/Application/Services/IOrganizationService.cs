using Domain.Organizations;

namespace Application.Services;

public interface IOrganizationService : IService<Organization>
{
    Task<string[]> GetScopesAsync(ScopeString[] scopeStrings);

    Task<ICollection<Organization>> GetUserOrganizationsAsync(Guid workspaceId, Guid userId);

    Task<bool> HasKeyBeenUsedAsync(Guid workspaceId, string key);

    Task<bool> ContainsUserAsync(Guid organizationId, Guid userId);

    /// <returns>True if a new organization membership was created.</returns>
    Task<bool> AddUserAsync(
        OrganizationUser organizationUser,
        ICollection<Guid> policies = null,
        ICollection<Guid> groups = null
    );
}