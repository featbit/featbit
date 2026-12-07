using Application.Bases.Exceptions;
using Domain.ReleaseMetricSourceConnections;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Services.EntityFrameworkCore;

public class ReleaseMetricSourceConnectionService(AppDbContext dbContext)
    : EntityFrameworkCoreService<ReleaseMetricSourceConnection>(dbContext), IReleaseMetricSourceConnectionService
{
    public async Task<ICollection<ReleaseMetricSourceConnection>> GetListAsync(Guid envId)
    {
        return await Queryable
            .Where(x => x.EnvId == envId && !x.IsDeleted)
            .OrderBy(x => x.Name)
            .ToListAsync();
    }

    public async Task<ReleaseMetricSourceConnection> GetAsync(Guid envId, Guid id)
    {
        var connection = await FindOneAsync(x => x.EnvId == envId && x.Id == id && !x.IsDeleted);
        if (connection == null)
        {
            throw new EntityNotFoundException(nameof(ReleaseMetricSourceConnection), $"{envId}-{id}");
        }

        return connection;
    }
}
