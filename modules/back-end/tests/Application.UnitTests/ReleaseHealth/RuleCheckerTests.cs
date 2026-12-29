using System.Linq.Expressions;
using Application.ReleaseHealth;
using Application.Services.ReleaseHealth;
using Domain.ReleaseHealth;

namespace Application.UnitTests.ReleaseHealth;

public class RuleCheckerTests
{
    private static readonly DateTime QueriedAt = new(2026, 12, 28, 10, 10, 7, DateTimeKind.Utc);

    private readonly MetricSourceBinding _binding = new()
    {
        Id = Guid.NewGuid(), EnvId = Guid.NewGuid(), MetricId = Guid.NewGuid()
    };
    private readonly List<FlagMetricMapping> _allMappings = [];
    private readonly List<MetricSnapshot> _allSnapshots = [];
    private readonly Mock<IFlagMetricMappingService> _mappings = new();
    private readonly Mock<IMetricSnapshotService> _snapshots = new();

    public RuleCheckerTests()
    {
        _mappings.Setup(x => x.FindManyAsync(It.IsAny<Expression<Func<FlagMetricMapping, bool>>>()))
            .ReturnsAsync((Expression<Func<FlagMetricMapping, bool>> predicate) =>
                _allMappings.Where(predicate.Compile()).ToList());
        _snapshots.Setup(x => x.FindManyAsync(It.IsAny<Expression<Func<MetricSnapshot, bool>>>()))
            .ReturnsAsync((Expression<Func<MetricSnapshot, bool>> predicate) =>
                _allSnapshots.Where(predicate.Compile()).ToList());
    }

    private FlagMetricMapping Map(Guid envId, params GuardRule[] rules)
    {
        var mapping = new FlagMetricMapping(envId, Guid.NewGuid(), _binding.MetricId, [..rules])
        {
            Id = Guid.NewGuid()
        };
        _allMappings.Add(mapping);

        return mapping;
    }

    private static GuardRule Rule(double threshold, int lookback = 5) => new()
    {
        Operator = RuleOperators.GreaterThan,
        Threshold = threshold,
        Reducer = RuleReducers.Maximum,
        LookbackMinutes = lookback
    };

    private void AddSnapshot(int minutesAgo, double value, string? failureReason = null, Guid? bindingId = null)
    {
        var queriedAt = QueriedAt.AddMinutes(-minutesAgo);
        _allSnapshots.Add(new MetricSnapshot(
            bindingId ?? _binding.Id, queriedAt, failureReason, [new MetricPoint(queriedAt.AddSeconds(-7), value)]));
    }

    private Task CheckAsync()
    {
        var contract = new MetricResultContract
        {
            MeasurementKind = MeasurementKinds.Gauge, Unit = new MetricUnit { Kind = MetricUnitKinds.Count }
        };
        var checker = new RuleChecker(_mappings.Object, _snapshots.Object);

        return checker.CheckAsync(new DueMetric(_binding, contract, DateTime.MinValue), QueriedAt);
    }

    [Fact]
    public async Task EveryRuleOfTheMetricInTheEnvironment_IsCheckedOnItsOwn()
    {
        var first = Map(_binding.EnvId, Rule(1), Rule(5));
        var second = Map(_binding.EnvId, Rule(2));
        var trend = Map(_binding.EnvId);
        var otherEnv = Map(Guid.NewGuid(), Rule(1));
        AddSnapshot(1, 3);
        AddSnapshot(0, 2);
        // the points of an earlier query configuration don't count
        AddSnapshot(1, 100, bindingId: Guid.NewGuid());

        await CheckAsync();

        Assert.Equal(first.Rules.Select(x => x.Id), first.RuleResults.Select(x => x.RuleId));
        Assert.Equal([true, false], first.RuleResults.Select(x => x.IsBreached));
        Assert.Equal(3, Assert.Single(second.RuleResults).Value);
        _mappings.Verify(x => x.SaveResultsAsync(first), Times.Once);
        _mappings.Verify(x => x.SaveResultsAsync(second), Times.Once);
        _mappings.Verify(x => x.SaveResultsAsync(trend), Times.Never);
        _mappings.Verify(x => x.SaveResultsAsync(otherEnv), Times.Never);
    }

    [Fact]
    public async Task OldestPointAWindowCanHave_IsRead()
    {
        var mapping = Map(_binding.EnvId, Rule(1, lookback: 5), Rule(1, lookback: 1));
        AddSnapshot(9, 9);
        AddSnapshot(4, 4);
        _allSnapshots.Add(new MetricSnapshot(_binding.Id, QueriedAt, null, []));

        await CheckAsync();

        // the newest point is 4 minutes old, so the 5-minute window starts 9 minutes ago
        Assert.Equal(9, mapping.RuleResults[0].Value);
        Assert.Equal(CheckReasons.NoData, mapping.RuleResults[1].Reason);
    }

    [Fact]
    public async Task FailedLatestQuery_IsTheReason()
    {
        var mapping = Map(_binding.EnvId, Rule(1));
        AddSnapshot(1, 3);
        AddSnapshot(0, 0, ConnectionTestReasons.Timeout);

        await CheckAsync();

        Assert.Equal(ConnectionTestReasons.Timeout, Assert.Single(mapping.RuleResults).Reason);

        // another API server ran a later query while this one was failing
        AddSnapshot(-1, 3);
        await CheckAsync();

        Assert.Null(Assert.Single(mapping.RuleResults).Reason);
    }

    [Fact]
    public async Task OnlyTrendMappings_ReadsNoSnapshots()
    {
        Map(_binding.EnvId);

        await CheckAsync();

        _snapshots.VerifyNoOtherCalls();
    }
}
