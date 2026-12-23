using Application.Services.ReleaseHealth;
using Domain.ReleaseHealth;

namespace Infrastructure.Services.EntityFrameworkCore.ReleaseHealth;

public class MetricMonitorService(AppDbContext dbContext)
    : EntityFrameworkCoreService<MetricMonitor>(dbContext), IMetricMonitorService
{
}
