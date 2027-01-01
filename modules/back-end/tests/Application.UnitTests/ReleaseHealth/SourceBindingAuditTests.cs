using System.Linq.Expressions;
using Application.ReleaseHealth;
using Application.Services.ReleaseHealth;
using Domain.ReleaseHealth;

namespace Application.UnitTests.ReleaseHealth;

public class SourceBindingAuditTests : AuditLogTestBase
{
    private readonly Mock<IMetricSourceService> _sources = new();
    private readonly Mock<IMetricSourceBindingService> _bindings = new();
    private readonly MetricSource _source = NewSource("Prom");
    private readonly MetricSource _otherSource = NewSource("Backup");
    private readonly List<MetricSource> _storedSources;
    private MetricSourceBinding? _current;

    public SourceBindingAuditTests()
    {
        _current = new MetricSourceBinding(
            EnvId, Metric.Id, Metric.CurrentVersionId, _source.Id, Configuration("up"), revision: 1)
        {
            Id = Guid.NewGuid()
        };
        _bindings.Setup(x => x.GetCurrentMetricVersionIdAsync(EnvId, Metric.Id)).ReturnsAsync(Metric.CurrentVersionId);
        _bindings.Setup(x => x.GetCurrentAsync(EnvId, Metric.CurrentVersionId)).ReturnsAsync(() => _current);
        _bindings.Setup(x => x.AddOneAsync(It.IsAny<MetricSourceBinding>()))
            .Callback((MetricSourceBinding binding) => binding.Id = CreatedId);

        _storedSources = [_otherSource, _source];
        _sources.Setup(x => x.GetAsync(EnvId, _source.Id)).ReturnsAsync(_source);
        _sources.Setup(x => x.GetAsync(EnvId, _otherSource.Id)).ReturnsAsync(_otherSource);
        _sources.Setup(x => x.FindOneAsync(It.IsAny<Expression<Func<MetricSource, bool>>>()))
            .ReturnsAsync((Expression<Func<MetricSource, bool>> condition) =>
                _storedSources.Find(condition.Compile().Invoke));
    }

    [Fact]
    public async Task FirstSave_RecordsTheNewBinding()
    {
        _current = null;

        await SaveAsync(_source, "up");

        AssertLog(
            "ReleaseMetricBinding", "Create", CreatedId, EnvId, "Error rate error_rate Prom",
            before: "",
            after: BindingJson(CreatedId, _source, revision: 1, "up"));
    }

    [Fact]
    public async Task NewQuery_RecordsBothRevisions()
    {
        await SaveAsync(_source, "down");

        AssertLog(
            "ReleaseMetricBinding", "Update", CreatedId, EnvId, "Error rate error_rate Prom",
            before: BindingJson(_current!.Id, _source, revision: 1, "up"),
            after: BindingJson(CreatedId, _source, revision: 2, "down"));
    }

    [Fact]
    public async Task OtherSource_RecordsTheNamesOfTheOldAndTheNewSource()
    {
        await SaveAsync(_otherSource, "up");

        AssertLog(
            "ReleaseMetricBinding", "Update", CreatedId, EnvId, "Error rate error_rate Backup",
            before: BindingJson(_current!.Id, _source, revision: 1, "up"),
            after: BindingJson(CreatedId, _otherSource, revision: 2, "up"));
    }

    [Fact]
    public async Task DeletedMetricAndOldSource_KeepTheirIdsWithoutNames()
    {
        StoredMetrics.Remove(Metric);
        _storedSources.Remove(_source);

        await SaveAsync(_otherSource, "up");

        AssertJson($$"""
            {
              "metric": { "key": "", "id": "{{Metric.Id}}", "name": "" },
              "metricVersion": null,
              "metricSource": { "id": "{{_source.Id}}", "name": "" },
              "revision": 1,
              "queryConfiguration": {{ConfigurationJson("up")}},
              "id": "{{_current!.Id}}",
              "name": "",
              "key": ""
            }
            """, Assert.Single(Logs).DataChange.Previous);
    }

    [Fact]
    public async Task KeywordOf513Characters_IsNotCutInsideAnEmoji()
    {
        Metric.Name = new string('n', 256);
        Metric.Key = new string('k', 128);
        // The emoji takes two characters, and with the two spaces its first one is the 512th of the keyword.
        _source.Name = new string('s', 125) + "\ud83d\ude00";

        await SaveAsync(_source, "down");

        var keyword = Assert.Single(Logs).Keyword;
        Assert.Equal(511, keyword.Length);
        Assert.Equal($"{Metric.Name} {Metric.Key} {new string('s', 125)}", keyword);
    }

    [Fact]
    public async Task SameConfiguration_RecordsNothing()
    {
        await SaveAsync(_source, "up");

        Assert.Empty(Logs);
    }

    [Fact]
    public async Task FailedSave_RecordsNothing()
    {
        _bindings.Setup(x => x.AddOneAsync(It.IsAny<MetricSourceBinding>())).ThrowsAsync(new TimeoutException());

        await Assert.ThrowsAsync<TimeoutException>(() => SaveAsync(_source, "down"));

        Assert.Empty(Logs);
    }

    private async Task SaveAsync(MetricSource source, string promql)
    {
        var handler = new UpsertSourceBindingHandler(
            Metrics.Object, _sources.Object, _bindings.Object, Mock.Of<IMetricMonitorService>(), User, Publisher.Object);
        var payload = new SourceBindingPayload
        {
            MetricSourceId = source.Id,
            QueryConfiguration = Configuration(promql)
        };

        await handler.Handle(new UpsertSourceBinding(WorkspaceId, OrgId, EnvId, Metric.Id, payload), Token);
    }

    private static MetricSource NewSource(string name) =>
        new(EnvId, name, MetricSourceProviderTypes.PrometheusCompatible, null, Secret) { Id = Guid.NewGuid() };

    private static QueryConfiguration Configuration(string promql) =>
        new() { Prometheus = new PrometheusQuery { Promql = promql, Step = "1m" }, SyncInterval = "5m" };

    private string BindingJson(Guid id, MetricSource source, int revision, string promql) => $$"""
        {
          "metric": { "key": "error_rate", "id": "{{Metric.Id}}", "name": "Error rate" },
          "metricVersion": 1,
          "metricSource": { "id": "{{source.Id}}", "name": "{{source.Name}}" },
          "revision": {{revision}},
          "queryConfiguration": {{ConfigurationJson(promql)}},
          "id": "{{id}}",
          "name": "Error rate",
          "key": "error_rate"
        }
        """;

    private static string ConfigurationJson(string promql) => $$"""
        {
          "prometheus": { "promql": "{{promql}}", "queryMode": "range", "step": "1m" },
          "azureMonitor": null,
          "syncInterval": "5m"
        }
        """;
}
