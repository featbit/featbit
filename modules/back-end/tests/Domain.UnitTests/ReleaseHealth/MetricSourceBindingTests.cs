using Domain.ReleaseHealth;

namespace Domain.UnitTests.ReleaseHealth;

public class MetricSourceBindingTests
{
    private static QueryConfiguration Prometheus(string query = "sum(up)", string step = "1m", string interval = "5m")
        => new()
        {
            Prometheus = new PrometheusQuery { Promql = query, Step = step, QueryMode = "instant" },
            SyncInterval = interval
        };

    [Fact]
    public void Query_RequiresExactlyOneValidProvider()
    {
        var config = new QueryConfiguration();
        Assert.False(config.HasValidQuery());
        config.AzureMonitor = new AzureMonitorQuery { Kql = "   " };
        Assert.False(config.HasValidQuery());
        config.AzureMonitor.Kql = "requests | count";
        Assert.True(config.HasValidQuery());
        config.Prometheus = Prometheus().Prometheus;
        Assert.False(config.HasValidQuery());
        Assert.False(Prometheus(" ").HasValidQuery());
        Assert.False(Prometheus(step: "2m").HasValidQuery());
        Assert.True(Prometheus(step: "15m").HasValidQuery());
        Assert.False(Prometheus(interval: "15m").HasValidSyncInterval());
    }

    [Fact]
    public void SameConfiguration_UsesExactQuerySourceStepAndInterval_AndIgnoresWorkerState()
    {
        var sourceId = Guid.NewGuid();
        var binding = new MetricSourceBinding(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), sourceId, Prometheus(), revision: 1)
        {
            QueryStatus = QueryStatuses.Succeeded, LastQueriedAt = DateTime.UtcNow
        };

        Assert.Equal("range", binding.QueryConfiguration.Prometheus.QueryMode);
        Assert.True(binding.HasSameConfiguration(sourceId, Prometheus()));
        Assert.False(binding.HasSameConfiguration(Guid.NewGuid(), Prometheus()));
        Assert.False(binding.HasSameConfiguration(sourceId, Prometheus("sum(up) ")));
        Assert.False(binding.HasSameConfiguration(sourceId, Prometheus("sum(UP)")));
        Assert.False(binding.HasSameConfiguration(sourceId, Prometheus(step: "5m")));
        Assert.False(binding.HasSameConfiguration(sourceId, Prometheus(interval: "1m")));
    }
}
