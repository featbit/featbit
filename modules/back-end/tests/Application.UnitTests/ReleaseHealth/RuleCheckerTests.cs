using System.Linq.Expressions;
using Application.ReleaseHealth;
using Application.Services;
using Application.Services.ReleaseHealth;
using Domain.Bases;
using Domain.FeatureFlags;
using Domain.ReleaseHealth;

namespace Application.UnitTests.ReleaseHealth;

public class RuleCheckerTests
{
    private static readonly DateTime LongAgo = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime QueriedAt = new(2026, 12, 28, 10, 10, 7, DateTimeKind.Utc);

    private readonly Metric _metric = new(
        Guid.NewGuid(), "errors", "Errors", null, null, 2, "Errors in each minute",
        new MetricResultContract
        {
            MeasurementKind = MeasurementKinds.Gauge, Unit = new MetricUnit { Kind = MetricUnitKinds.Count }
        }, Guid.Empty) { Id = Guid.NewGuid() };
    private readonly MetricSourceBinding _binding = new()
    {
        Id = Guid.NewGuid(), EnvId = Guid.NewGuid(), Revision = 1
    };
    private readonly MetricMonitor _monitor;
    private readonly List<FlagMetricMapping> _allMappings = [];
    private readonly List<MetricSnapshot> _allSnapshots = [];
    private readonly List<MetricSourceBinding> _allBindings = [];
    private readonly List<Alert> _allAlerts = [];
    private readonly List<FeatureFlag> _allFlags = [];
    private readonly List<(WebhookAlert Alert, Guid WebhookId)> _sent = [];
    private readonly Mock<IFlagMetricMappingService> _mappings;
    private readonly Mock<IMetricSnapshotService> _snapshots;
    private readonly Mock<IAlertService> _alerts;
    private readonly RuleChecker _checker;

    public RuleCheckerTests()
    {
        _metric.Update("Errors", null, null, 2, "New meaning", _metric.GetCurrentVersion().ResultContract, Guid.Empty);
        _binding.MetricId = _metric.Id;
        _binding.MetricVersionId = _metric.CurrentVersionId;
        _allBindings.Add(_binding);
        // a binding of the previous metric version, saved late: it is not in use, so it must not stop any check
        AddBinding(_metric.Versions[0].Id, revision: 2);
        _monitor = new MetricMonitor(_binding.EnvId, _metric.Id) { IsPaused = false, UpdatedAt = LongAgo };

        _mappings = Serve<IFlagMetricMappingService, FlagMetricMapping>(_allMappings);
        _mappings.Setup(x => x.TrySaveResultsAsync(It.IsAny<FlagMetricMapping>(), QueriedAt)).ReturnsAsync(true);
        _snapshots = Serve<IMetricSnapshotService, MetricSnapshot>(_allSnapshots);
        _alerts = Serve<IAlertService, Alert>(_allAlerts);
        _alerts.Setup(x => x.AddOneAsync(It.IsAny<Alert>())).Callback<Alert>(_allAlerts.Add);
        _alerts.Setup(x => x.TryRecoverAsync(It.IsAny<Alert>())).ReturnsAsync(true);
        var webhookHandler = new Mock<IWebhookHandler>();
        webhookHandler.Setup(x => x.HandleAsync(_binding.EnvId, It.IsAny<WebhookAlert>(), It.IsAny<Guid>()))
            .Callback<Guid, WebhookAlert, Guid>((_, alert, webhookId) => _sent.Add((alert, webhookId)));

        _checker = new RuleChecker(
            _mappings.Object, _snapshots.Object, Serve<IMetricMonitorService, MetricMonitor>([_monitor]).Object,
            Serve<IMetricSourceBindingService, MetricSourceBinding>(_allBindings).Object, _alerts.Object,
            Serve<IFeatureFlagService, FeatureFlag>(_allFlags).Object, webhookHandler.Object);
    }

    private static Mock<TService> Serve<TService, T>(List<T> all) where TService : class, IService<T> where T : Entity
    {
        var service = new Mock<TService>();
        service.Setup(x => x.FindOneAsync(It.IsAny<Expression<Func<T, bool>>>()))
            .ReturnsAsync((Expression<Func<T, bool>> predicate) => all.FirstOrDefault(predicate.Compile())!);
        service.Setup(x => x.FindManyAsync(It.IsAny<Expression<Func<T, bool>>>()))
            .ReturnsAsync((Expression<Func<T, bool>> predicate) => all.Where(predicate.Compile()).ToList());
        service.Setup(x => x.AnyAsync(It.IsAny<Expression<Func<T, bool>>>()))
            .ReturnsAsync((Expression<Func<T, bool>> predicate) => all.Any(predicate.Compile()));

        return service;
    }

    private void AddBinding(Guid versionId, int revision) => _allBindings.Add(new MetricSourceBinding
    {
        EnvId = _binding.EnvId, MetricId = _metric.Id, MetricVersionId = versionId, Revision = revision,
        CreatedAt = DateTime.UtcNow
    });

    private FlagMetricMapping Map(Guid envId, params GuardRule[] rules)
    {
        var mapping = new FlagMetricMapping(envId, Guid.NewGuid(), _binding.MetricId, [..rules])
        {
            Id = Guid.NewGuid()
        };
        _allMappings.Add(mapping);
        _allFlags.Add(new FeatureFlag { Id = mapping.FlagId });

        return mapping;
    }

    private static GuardRule Rule(double threshold, int lookback = 5) => new()
    {
        Name = "Too many errors",
        Severity = RuleSeverities.Critical,
        WebhookId = Guid.NewGuid(),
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

    private Task CheckAsync() =>
        _checker.CheckAsync(new DueMetric(_binding, _metric, _metric.GetCurrentVersion(), LongAgo), QueriedAt);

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
        _mappings.Verify(x => x.TrySaveResultsAsync(first, QueriedAt), Times.Once);
        _mappings.Verify(x => x.TrySaveResultsAsync(second, QueriedAt), Times.Once);
        _mappings.Verify(x => x.TrySaveResultsAsync(trend, QueriedAt), Times.Never);
        _mappings.Verify(x => x.TrySaveResultsAsync(otherEnv, QueriedAt), Times.Never);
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

    [Fact]
    public async Task Alert_IsTriggeredOnceAndRecoversOnce()
    {
        var mapping = Map(_binding.EnvId, Rule(1), Rule(5));
        var rule = mapping.Rules[0];
        AddSnapshot(0, 3);

        await CheckAsync();
        await CheckAsync();

        var alert = Assert.Single(_allAlerts);
        Assert.Equal((rule.Id, mapping.FlagId, null), (alert.RuleId, alert.FlagId, alert.RecoveredAt));
        Assert.Equal((alert.Trigger, rule.WebhookId), Assert.Single(_sent));
        Assert.Equal(alert.Id, alert.Trigger.Id);
        Assert.Equal(alert.TriggeredAt, alert.Trigger.Evaluation.CheckedAt);
        Assert.Equal(3, alert.Trigger.Evaluation.Value);
        Assert.Equal(RuleSeverities.Critical, alert.Trigger.Evaluation.HealthStatus);
        Assert.Equal([RuleSeverities.Critical, RuleResult.Healthy], mapping.RuleResults.Select(x => x.HealthStatus));

        // edit the rule while its alert is open: the recovery uses the new threshold and webhook
        rule.Threshold = 10;
        rule.WebhookId = Guid.NewGuid();
        await CheckAsync();

        _alerts.Verify(x => x.TryRecoverAsync(alert), Times.Once);
        Assert.Equal(2, _sent.Count);
        Assert.Equal((alert.Recovery, rule.WebhookId), _sent[1]);
        Assert.Equal((alert.Id, alert.TriggeredAt), (alert.Recovery.Id, alert.Recovery.TriggeredAt));
        Assert.Equal(alert.RecoveredAt, alert.Recovery.RecoveredAt);
        Assert.Equal(10, alert.Recovery.Rule.Condition.Threshold);
        Assert.Equal(RuleResult.Healthy, alert.Recovery.Evaluation.HealthStatus);
        Assert.Equal(RuleResult.Healthy, mapping.RuleResults[0].HealthStatus);
    }

    [Fact]
    public async Task SustainTime_IsReadFromTheOldestPointItCanNeed()
    {
        var rule = Rule(1);
        rule.DataDelayMinutes = 4;
        rule.SustainMinutes = 6;
        rule.Reducer = RuleReducers.Minimum;
        var mapping = Map(_binding.EnvId, rule);
        // the points are 5 minutes apart, as long as the lookback, and only the oldest one is below the threshold
        AddSnapshot(8, 3);
        AddSnapshot(13, 3);
        AddSnapshot(18, 3);
        AddSnapshot(23, 0);
        _allSnapshots.Add(new MetricSnapshot(_binding.Id, QueriedAt, null, []));

        await CheckAsync();

        // the window that ends 18 minutes ago includes the low point, so the breach lasted 5 minutes, not 6
        Assert.True(Assert.Single(mapping.RuleResults).IsBreached);
        Assert.Equal(RuleResult.Healthy, mapping.RuleResults[0].HealthStatus);
        Assert.Empty(_allAlerts);

        rule.SustainMinutes = 5;
        await CheckAsync();

        Assert.Single(_allAlerts);
    }

    [Theory]
    [InlineData("replaced query")]
    [InlineData("new metric version")]
    [InlineData("paused")]
    [InlineData("resumed again")]
    [InlineData("results of a later query")]
    [InlineData("deleted flag")]
    public async Task OutdatedCheckOrDeletedFlag_ChangesNoAlert(string reason)
    {
        Map(_binding.EnvId, Rule(1));
        AddSnapshot(0, 3);
        switch (reason)
        {
            case "replaced query": AddBinding(_binding.MetricVersionId, revision: 2); break;
            case "new metric version": AddBinding(Guid.NewGuid(), revision: 1); break;
            case "paused": _monitor.Pause(); break;
            case "resumed again": _monitor.UpdatedAt = QueriedAt; break;
            case "deleted flag": _allFlags.Clear(); break;
            default: _mappings.Setup(x => x.TrySaveResultsAsync(_allMappings[0], QueriedAt)).ReturnsAsync(false); break;
        }

        await CheckAsync();

        Assert.Empty(_allAlerts);
        Assert.Empty(_sent);
    }

    [Fact]
    public async Task RecoveryTheOtherServerSaved_IsNotSentAgain()
    {
        Map(_binding.EnvId, Rule(1));
        AddSnapshot(0, 3);
        await CheckAsync();

        _alerts.Setup(x => x.TryRecoverAsync(It.IsAny<Alert>())).ReturnsAsync(false);
        _allMappings[0].Rules[0].Threshold = 10;
        await CheckAsync();

        Assert.Null(Assert.Single(_sent).Alert.RecoveredAt);
    }

    [Fact]
    public async Task NoData_KeepsTheAlertOpen()
    {
        var mapping = Map(_binding.EnvId, Rule(1));
        AddSnapshot(0, 3);
        await CheckAsync();

        AddSnapshot(-1, 0, ConnectionTestReasons.Timeout);
        await CheckAsync();

        Assert.Null(Assert.Single(mapping.RuleResults).HealthStatus);
        Assert.Null(Assert.Single(_allAlerts).RecoveredAt);
        Assert.Single(_sent);
    }
}
