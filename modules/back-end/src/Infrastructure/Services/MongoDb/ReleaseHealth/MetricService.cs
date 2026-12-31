using Application.Bases.Exceptions;
using Application.Bases.Models;
using Application.ReleaseHealth;
using Application.Services.ReleaseHealth;
using Domain.ReleaseHealth;
using MongoDB.Driver;
using MongoDB.Driver.Linq;

namespace Infrastructure.Services.MongoDb.ReleaseHealth;

public class MetricService(MongoDbClient mongoDb)
    : MongoDbService<Metric>(mongoDb), IMetricService
{
    public async Task<Metric> GetAsync(Guid projectId, Guid id)
    {
        var metric = await FindOneAsync(x => x.ProjectId == projectId && x.Id == id);

        return metric ?? throw new EntityNotFoundException(nameof(Metric), id.ToString());
    }

    public async Task<PagedResult<Metric>> GetListAsync(Guid projectId, MetricFilter filter)
    {
        var query = Queryable.Where(x => x.ProjectId == projectId);

        var totalCount = await query.CountAsync();
        var items = await query
            .OrderByDescending(x => x.CreatedAt)
            .ThenBy(x => x.Id)
            .Skip(filter.PageIndex * filter.PageSize)
            .Take(filter.PageSize)
            .ToListAsync();

        return new PagedResult<Metric>(totalCount, items);
    }
}
