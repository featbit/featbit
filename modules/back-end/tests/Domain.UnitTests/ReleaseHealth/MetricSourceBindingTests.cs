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

    private static DateTime At(string time) => DateTime.Parse($"2026-12-23T{time}Z").ToUniversalTime();

    [Theory]
    [InlineData("1m", null, true)]
    [InlineData("1m", "10:06:59.999", true)]
    [InlineData("1m", "10:07:00", false)]
    [InlineData("5m", "10:04:59.999", true)]
    [InlineData("5m", "10:05:00", false)]
    public void Binding_IsDueOnceInEverySyncInterval(string interval, string? lastQueriedAt, bool expected)
    {
        var binding = new MetricSourceBinding
        {
            QueryConfiguration = Prometheus(interval: interval),
            LastQueriedAt = lastQueriedAt == null ? null : At(lastQueriedAt)
        };

        Assert.Equal(expected, binding.IsDue(At("10:07:12")));
    }

    [Theory]
    [InlineData("1m", null, "09:37:00")]
    [InlineData("1m", "10:36:30", "10:26:00")]
    [InlineData("5m", "10:36:30", "10:25:00")]
    // the overlap doesn't make the range longer than the maximum
    [InlineData("1m", "09:40:00", "09:37:00")]
    // Azure Monitor has no step, and starts on the hour
    [InlineData(null, null, "09:00:00")]
    [InlineData(null, "10:36:30", "10:00:00")]
    public void QueryRange_StartsShortlyBeforeTheLastSuccess(string? step, string? lastSucceededAt, string expected)
    {
        var azureMonitor = new QueryConfiguration { AzureMonitor = new AzureMonitorQuery { Kql = "requests" } };
        var binding = new MetricSourceBinding
        {
            QueryConfiguration = step == null ? azureMonitor : Prometheus(step: step)
        };

        var start = binding.GetQueryStart(At("10:37:12"), lastSucceededAt == null ? null : At(lastSucceededAt));

        Assert.Equal(At(expected), start);
    }
}
