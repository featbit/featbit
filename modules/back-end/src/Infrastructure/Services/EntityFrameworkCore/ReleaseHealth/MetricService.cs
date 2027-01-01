using Application.Bases.Exceptions;
using Application.Bases.Models;
using Application.ReleaseHealth;
using Application.Services.ReleaseHealth;
using Domain.ReleaseHealth;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Services.EntityFrameworkCore.ReleaseHealth;

public class MetricService(AppDbContext dbContext)
    : EntityFrameworkCoreService<Metric>(dbContext), IMetricService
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
