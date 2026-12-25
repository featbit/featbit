using Domain.Environments;
using Environment = Domain.Environments.Environment;

namespace Application.Services;

public interface IEnvironmentService : IService<Environment>
{
    Task<Domain.Organizations.Organization> GetOrganizationAsync(Guid envId);

    Task<Dictionary<Guid, string>> GetServesAsync(Guid organizationId, Guid[] envIds);

    Task<RpSecret[]> GetRpSecretsAsync(Guid[] envIds);

    Task<ResourceDescriptor> GetResourceDescriptorAsync(Guid envId);

    Task<ICollection<SecretCache>> GetSecretCachesAsync();

    Task AddWithBuiltInPropsAsync(Environment env);

    Task AddManyWithBuiltInPropsAsync(ICollection<Environment> envs);

    Task DeleteAsync(Guid id);

    Task DeleteManyAsync(ICollection<Guid> ids);

    Task<bool> HasKeyBeenUsedAsync(Guid projectId, string key);

    Task<string> GetProjectEnvAsync(Guid envId);
}
