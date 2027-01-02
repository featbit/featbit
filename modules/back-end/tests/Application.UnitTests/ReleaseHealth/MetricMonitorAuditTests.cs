using System.Linq.Expressions;
using System.Text.Json;
using Application.ReleaseHealth;
using Application.Services.ReleaseHealth;
using Domain.ReleaseHealth;

namespace Application.UnitTests.ReleaseHealth;

public class MetricMonitorAuditTests : AuditLogTestBase
{
    private readonly Mock<IMetricMonitorService> _monitors = new();
    private readonly MetricMonitor _monitor;

    public MetricMonitorAuditTests()
    {
        _monitor = new MetricMonitor(EnvId, Metric.Id) { Id = Guid.NewGuid() };
        _monitors.Setup(x => x.FindOneAsync(It.IsAny<Expression<Func<MetricMonitor, bool>>>())).ReturnsAsync(_monitor);
    }

    [Fact]
    public async Task Pause_RecordsTheMonitorBeforeAndAfter()
    {
        _monitor.IsPaused = false;

        await PauseAsync();

        AssertLog(
            "ReleaseMetricMonitor", "Pause", _monitor.Id, EnvId, "Error rate error_rate",
            before: MonitorJson(isPaused: false),
            after: MonitorJson(isPaused: true));
    }

    [Fact]
    public async Task Resume_RecordsTheMonitorBeforeAndAfter()
    {
        _monitor.IsPaused = true;

        await ResumeAsync();

        AssertLog(
            "ReleaseMetricMonitor", "Resume", _monitor.Id, EnvId, "Error rate error_rate",
            before: MonitorJson(isPaused: true),
            after: MonitorJson(isPaused: false));
    }

    [Fact]
    public async Task Pause_OfAPausedMonitor_RecordsNothing()
    {
        _monitor.IsPaused = true;

        await PauseAsync();

        Assert.Empty(Logs);
    }

    [Fact]
    public async Task Resume_OfARunningMonitor_RecordsNothing()
    {
        _monitor.IsPaused = false;

        await ResumeAsync();

        Assert.Empty(Logs);
    }

    [Fact]
    public async Task DeletedMetric_KeepsItsIdWithoutAName()
    {
        _monitor.IsPaused = false;
        StoredMetrics.Remove(Metric);

        await PauseAsync();

        AssertJson($$"""
            {
              "metric": { "key": "", "id": "{{Metric.Id}}", "name": "" },
              "isPaused": true,
              "id": "{{_monitor.Id}}",
              "name": "",
              "key": ""
            }
            """, Assert.Single(Logs).DataChange.Current);
    }

    [Fact]
    public async Task Pause_WhenTheSaveFails_RecordsNothing()
    {
        _monitor.IsPaused = false;
        _monitors.Setup(x => x.UpdateAsync(_monitor)).ThrowsAsync(new TimeoutException());

        await Assert.ThrowsAsync<TimeoutException>(PauseAsync);

        Assert.Empty(Logs);
    }

    [Fact]
    public async Task Resume_WhenTheSaveFails_RecordsNothing()
    {
        _monitor.IsPaused = true;
        _monitors.Setup(x => x.UpdateAsync(_monitor)).ThrowsAsync(new TimeoutException());

        await Assert.ThrowsAsync<TimeoutException>(ResumeAsync);

        Assert.Empty(Logs);
    }

    private async Task PauseAsync() =>
        await new PauseMetricHandler(Metrics.Object, _monitors.Object, User, Publisher.Object).Handle(
            new PauseMetric { WorkspaceId = WorkspaceId, OrgId = OrgId, EnvId = EnvId, MetricId = Metric.Id }, Token);

    private async Task ResumeAsync() =>
        await new ResumeMetricHandler(Metrics.Object, _monitors.Object, User, Publisher.Object).Handle(
            new ResumeMetric { WorkspaceId = WorkspaceId, OrgId = OrgId, EnvId = EnvId, MetricId = Metric.Id }, Token);

    private string MonitorJson(bool isPaused) => $$"""
        {
          "metric": { "key": "error_rate", "id": "{{Metric.Id}}", "name": "Error rate" },
          "isPaused": {{JsonSerializer.Serialize(isPaused)}},
          "id": "{{_monitor.Id}}",
          "name": "Error rate",
          "key": "error_rate"
        }
        """;
}
