using System.Linq.Expressions;
using Application.Bases;
using Application.Bases.Exceptions;
using Application.ReleaseHealth;
using Application.Services;
using Application.Services.ReleaseHealth;
using Domain.ReleaseHealth;

namespace Application.UnitTests.ReleaseHealth;

public class MetricCollectorTests
{
    private readonly Guid _envId = Guid.NewGuid();
    private readonly Metric _metric;
    private readonly MetricSource _source;
    private readonly List<MetricSourceBinding> _bindings = [];
    private readonly MetricMonitor _monitor;
    private readonly FlagMetricMapping _guard;
    private readonly Mock<IFlagMetricMappingService> _mappings = new();
    private readonly Mock<IMetricService> _metrics = new();
    private readonly Mock<IMetricSourceBindingService> _bindingService = new();
    private readonly Mock<IMetricSourceService> _sources = new();
    private readonly Mock<IMetricSnapshotService> _snapshots = new();
    private readonly Mock<ICredentialProtector> _protector = new();
    private readonly Mock<IConnectionTester> _tester = new();
    private readonly MetricCollector _collector;

    private PreviewResult _result = null!;
    private int _queryCount;
    private MetricSnapshot _saved = null!;

    public MetricCollectorTests()
    {
        _metric = new Metric(Guid.NewGuid(), "errors", "Errors", null, null, 2, "Error percentage", Contract(50), Guid.Empty)
        {
            Id = Guid.NewGuid()
        };
        _source = new MetricSource(_envId, "Prometheus", MetricSourceProviderTypes.PrometheusCompatible, null, null)
        {
            Id = Guid.NewGuid()
        };

        _monitor = new MetricMonitor(_envId, _metric.Id);
        _monitor.Resume();

        var rule = new GuardRule
        {
            Operator = RuleOperators.GreaterThan, Threshold = 10, Reducer = RuleReducers.Latest, LookbackMinutes = 5
        };
        _guard = new FlagMetricMapping(_envId, Guid.NewGuid(), _metric.Id, [rule]);
        _mappings.Setup(x => x.GetMetricsInUseAsync()).ReturnsAsync([(_envId, _metric.Id)]);
        _mappings.Setup(x => x.FindManyAsync(It.IsAny<Expression<Func<FlagMetricMapping, bool>>>()))
            .ReturnsAsync([_guard]);
        var monitors = new Mock<IMetricMonitorService>();
        monitors.Setup(x => x.FindManyAsync(It.IsAny<Expression<Func<MetricMonitor, bool>>>())).ReturnsAsync([_monitor]);
        monitors.Setup(x => x.AnyAsync(It.IsAny<Expression<Func<MetricMonitor, bool>>>())).ReturnsAsync(true);
        var alerts = new Mock<IAlertService>();
        alerts.Setup(x => x.FindManyAsync(It.IsAny<Expression<Func<Alert, bool>>>())).ReturnsAsync([]);
        _metrics.Setup(x => x.FindManyAsync(It.IsAny<Expression<Func<Metric, bool>>>())).ReturnsAsync([_metric]);
        _bindingService.Setup(x => x.GetCurrentListAsync(It.IsAny<Guid[]>())).ReturnsAsync(_bindings);
        _bindingService.Setup(x => x.TryStartQueryAsync(It.IsAny<MetricSourceBinding>(), It.IsAny<DateTime>()))
            .ReturnsAsync(true);
        _sources.Setup(x => x.FindOneAsync(It.IsAny<Expression<Func<MetricSource, bool>>>())).ReturnsAsync(_source);
        _snapshots.Setup(x => x.AddOneAsync(It.IsAny<MetricSnapshot>())).Callback<MetricSnapshot>(x => _saved = x);
        _snapshots.Setup(x => x.FindManyAsync(It.IsAny<Expression<Func<MetricSnapshot, bool>>>()))
            .ReturnsAsync(() => [_saved]);
        _tester.Setup(x => x.ProviderType).Returns(MetricSourceProviderTypes.PrometheusCompatible);
        _tester.Setup(x => x.PreviewAsync(
                _source.Settings, null, It.IsAny<QueryConfiguration>(), It.IsAny<DateTime>(), It.IsAny<DateTime>(),
                CancellationToken.None))
            .ReturnsAsync(() => { _queryCount++; return _result; });

        _collector = new MetricCollector(
            _mappings.Object, monitors.Object, _metrics.Object, _bindingService.Object, _sources.Object,
            _snapshots.Object, _protector.Object, [_tester.Object],
            new RuleChecker(
                _mappings.Object, _snapshots.Object, monitors.Object, _bindingService.Object, alerts.Object,
                Mock.Of<IFeatureFlagService>(), Mock.Of<IWebhookHandler>()));
    }

    private static MetricResultContract Contract(double maximum) => new()
    {
        MeasurementKind = MeasurementKinds.Ratio,
        Unit = new MetricUnit { Kind = MetricUnitKinds.Percent },
        Constraints = new MetricConstraints { Maximum = maximum }
    };

    private MetricSourceBinding Bind(Guid versionId, Guid? envId = null, DateTime? lastQueriedAt = null)
    {
        var query = new QueryConfiguration
        {
            Prometheus = new PrometheusQuery { Promql = "errors", Step = "1m" }, SyncInterval = "1m"
        };
        var binding = new MetricSourceBinding(envId ?? _envId, _metric.Id, versionId, _source.Id, query, 1)
        {
            Id = Guid.NewGuid(), LastQueriedAt = lastQueriedAt
        };
        _bindings.Add(binding);
        return binding;
    }

    private async Task<MetricSourceBinding> CollectAsync(DateTime resumedAt = default)
    {
        var version = _metric.GetCurrentVersion();
        var binding = Bind(version.Id);
        await _collector.CollectAsync(new DueMetric(binding, _metric, version, resumedAt), CancellationToken.None);
        return binding;
    }

    [Fact]
    public async Task NewestVersionWithABinding_IsDueWithItsOwnContract()
    {
        var first = _metric.GetCurrentVersion();
        _metric.Update("Errors", null, null, 2, "Error percentage", Contract(60), Guid.Empty);
        var second = _metric.GetCurrentVersion();
        _metric.Update("Errors", null, null, 2, "Error percentage", Contract(70), Guid.Empty);
        Bind(first.Id);
        var expected = Bind(second.Id);
        // the latest version is only bound in another environment
        Bind(_metric.CurrentVersionId, Guid.NewGuid());

        var due = Assert.Single(await _collector.GetDueAsync(DateTime.UtcNow));

        Assert.Same(expected, due.Binding);
        Assert.Same(_metric, due.Metric);
        Assert.Same(second, due.Version);
    }

    [Fact]
    public async Task OlderVersion_IsNotQueriedInsteadOfOneThatIsNotDue()
    {
        var now = DateTime.UtcNow;
        Bind(_metric.CurrentVersionId);
        _metric.Update("Errors", null, null, 2, "Error percentage", Contract(60), Guid.Empty);
        Bind(_metric.CurrentVersionId, lastQueriedAt: now);

        Assert.Empty(await _collector.GetDueAsync(now));
    }

    [Fact]
    public async Task NoBindingOrDeletedMetric_IsNotDue()
    {
        Assert.Empty(await _collector.GetDueAsync(DateTime.UtcNow));

        Bind(_metric.CurrentVersionId);
        _metrics.Setup(x => x.FindManyAsync(It.IsAny<Expression<Func<Metric, bool>>>())).ReturnsAsync([]);
        Assert.Empty(await _collector.GetDueAsync(DateTime.UtcNow));
    }

    [Fact]
    public async Task PausedMetric_IsDueOnlyAfterItIsResumed()
    {
        Bind(_metric.CurrentVersionId);
        _monitor.Pause();
        Assert.Empty(await _collector.GetDueAsync(DateTime.UtcNow));

        _monitor.Resume();
        var due = Assert.Single(await _collector.GetDueAsync(DateTime.UtcNow));
        Assert.Equal(_monitor.UpdatedAt, due.ResumedAt);
    }

    [Fact]
    public async Task Success_KeepsNumbersSinceTheResume()
    {
        var resumedAt = DateTime.UtcNow.AddMinutes(-5);
        var kept = new MetricPoint(resumedAt, 12.5);
        _result = PreviewResult.Ok([
            new MetricPoint(resumedAt.AddMinutes(-1), 90), kept, new MetricPoint(resumedAt.AddMinutes(1), double.NaN)
        ]);

        var binding = await CollectAsync(resumedAt);

        Assert.Equal(binding.Id, _saved.BindingId);
        Assert.Equal(QueryStatuses.Succeeded, _saved.Status);
        Assert.Null(_saved.FailureReason);
        Assert.Equal([kept], _saved.Points);
        _bindingService.Verify(x => x.FinishQueryAsync(binding.Id, QueryStatuses.Succeeded), Times.Once);
    }

    [Fact]
    public async Task ProviderFailureOrInvalidValue_FailsWithItsReason()
    {
        _result = PreviewResult.Failed(ConnectionTestReasons.Timeout);
        await VerifyFailedAsync(ConnectionTestReasons.Timeout);

        // one value above the maximum fails the whole query
        _result = PreviewResult.Ok([new MetricPoint(DateTime.UtcNow, 1), new MetricPoint(DateTime.UtcNow, 50.1)]);
        await VerifyFailedAsync(PreviewReasons.ValueOutOfRange);
    }

    [Fact]
    public async Task UnreadableCredentialOrOtherProvider_FailsWithoutQuerying()
    {
        _source.Credential = "encrypted";
        _protector.Setup(x => x.Unprotect(_envId, "encrypted"))
            .Throws(new BusinessException(ErrorCodes.CredentialKeyMissingOrInvalid));

        await VerifyFailedAsync(ErrorCodes.CredentialKeyMissingOrInvalid);

        _source.ProviderType = MetricSourceProviderTypes.AzureMonitor;
        await VerifyFailedAsync(ErrorCodes.QueryProviderMismatch);

        Assert.Equal(0, _queryCount);
    }

    [Fact]
    public async Task Rules_AreCheckedWithTheResultOfTheQuery()
    {
        _result = PreviewResult.Ok([new MetricPoint(DateTime.UtcNow, 12.5)]);
        await CollectAsync();

        var result = Assert.Single(_guard.RuleResults);
        Assert.Equal(12.5, result.Value);
        Assert.True(result.IsBreached);
        _mappings.Verify(x => x.TrySaveResultsAsync(_guard, _saved.QueriedAt), Times.Once);
    }

    private async Task VerifyFailedAsync(string reason)
    {
        var binding = await CollectAsync();

        Assert.Equal(QueryStatuses.Failed, _saved.Status);
        Assert.Equal(reason, _saved.FailureReason);
        Assert.Empty(_saved.Points);
        _bindingService.Verify(x => x.FinishQueryAsync(binding.Id, QueryStatuses.Failed), Times.Once);
    }

    [Fact]
    public async Task QueryStartedByAnotherServerOrDeletedSource_IsSkipped()
    {
        _bindingService.Setup(x => x.TryStartQueryAsync(It.IsAny<MetricSourceBinding>(), It.IsAny<DateTime>()))
            .ReturnsAsync(false);
        await CollectAsync();

        _bindingService.Invocations.Clear();
        _sources.Setup(x => x.FindOneAsync(It.IsAny<Expression<Func<MetricSource, bool>>>()))
            .ReturnsAsync((MetricSource)null!);
        await CollectAsync();

        _bindingService.VerifyNoOtherCalls();
        _mappings.VerifyNoOtherCalls();
        Assert.Null(_saved);
        Assert.Equal(0, _queryCount);
    }
}
