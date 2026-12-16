using Domain.ReleaseHealth;

namespace Domain.UnitTests.ReleaseHealth;

public class SourceBindingTests
{
    private static SourceQuery Query(string step = "1m", string syncInterval = "1m", string promql = "sum(up)") => new()
    {
        Prometheus = new PrometheusQuery { Promql = promql, Step = step, SyncInterval = syncInterval }
    };

    [Theory]
    [InlineData("1m", "1m", true)]
    [InlineData("15m", "5m", true)]
    [InlineData("5s", "1m", false)]
    [InlineData("1m", "15m", false)]
    [InlineData(null, "1m", false)]
    public void Query_AllowsOnlyTheSupportedStepsAndSyncIntervals(string step, string syncInterval, bool valid)
    {
        Assert.Equal(valid, Query(step, syncInterval).IsValid(MetricSourceProviderTypes.PrometheusCompatible));
    }

    [Fact]
    public void Query_NeedsPromqlWithinTheLengthLimit_AndTheQueryOfTheProvider()
    {
        Assert.False(Query(promql: " ").IsValid(MetricSourceProviderTypes.PrometheusCompatible));
        Assert.False(Query(promql: new string('a', PrometheusQuery.MaxPromqlLength + 1))
            .IsValid(MetricSourceProviderTypes.PrometheusCompatible));
        Assert.False(Query().IsValid(MetricSourceProviderTypes.AzureMonitor));
    }

    [Fact]
    public void New_SetsTheRangeModeAndNotQueried()
    {
        var query = Query();
        query.Prometheus.QueryMode = "instant";

        var binding = new SourceBinding(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 1, query, Guid.NewGuid());

        Assert.Equal(PrometheusQuery.RangeMode, binding.Query.Prometheus.QueryMode);
        Assert.Equal(QueryStatuses.NotQueried, binding.QueryStatus);
        Assert.Null(binding.LastQueriedAt);
    }

    [Fact]
    public void HasSameSource_ComparesTheMetricSourceAndEveryQueryField()
    {
        var sourceId = Guid.NewGuid();
        var binding = new SourceBinding(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), sourceId, 1, Query(), Guid.NewGuid());

        Assert.True(binding.HasSameSource(sourceId, Query()));
        Assert.False(binding.HasSameSource(Guid.NewGuid(), Query()));
        Assert.False(binding.HasSameSource(sourceId, Query(step: "5m")));
        Assert.False(binding.HasSameSource(sourceId, Query(syncInterval: "5m")));
        Assert.False(binding.HasSameSource(sourceId, Query(promql: "sum(up) * 100")));
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(100, true)]
    [InlineData(-0.1, false)]
    [InlineData(100.1, false)]
    [InlineData(double.NaN, false)]
    public void Accepts_KeepsValuesWithinTheUnitRange(double value, bool accepted)
    {
        var contract = new MetricResultContract
        {
            MeasurementKind = MeasurementKinds.Gauge,
            Unit = new MetricUnit { Kind = MetricUnitKinds.Percent }
        };

        Assert.Equal(accepted, contract.Accepts(value));
    }

    [Theory]
    [InlineData(10, true)]
    [InlineData(9.9, false)]
    [InlineData(50.1, false)]
    public void Accepts_KeepsValuesWithinTheConstraints(double value, bool accepted)
    {
        var contract = new MetricResultContract
        {
            MeasurementKind = MeasurementKinds.Gauge,
            Unit = new MetricUnit { Kind = MetricUnitKinds.Count },
            Constraints = new MetricConstraints { Minimum = 10, Maximum = 50 }
        };

        Assert.Equal(accepted, contract.Accepts(value));
    }
}
