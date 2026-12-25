using Domain.RelayProxies;
using Application.Bases.Models;
using Application.RelayProxies;

namespace Application.Services;

public interface IRelayProxyService : IService<RelayProxy>
{
    Task<RelayProxy> GetAsync(Guid organizationId, Guid id);

    Task DeleteAsync(Guid organizationId, Guid id);

    Task<PagedResult<RelayProxy>> GetListAsync(Guid organizationId, RelayProxyFilter filter);

    Task<bool> IsNameUsedAsync(Guid organizationId, string name);
}
