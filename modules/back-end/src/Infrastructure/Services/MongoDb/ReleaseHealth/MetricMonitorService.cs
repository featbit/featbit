using Application.Services.ReleaseHealth;
using Domain.ReleaseHealth;

namespace Infrastructure.Services.MongoDb.ReleaseHealth;

public class MetricMonitorService(MongoDbClient mongoDb)
    : MongoDbService<MetricMonitor>(mongoDb), IMetricMonitorService
{
}
