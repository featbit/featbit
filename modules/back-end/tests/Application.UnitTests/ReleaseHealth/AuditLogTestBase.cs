using System.Linq.Expressions;
using System.Text.Json.Nodes;
using Application.ReleaseHealth;
using Application.Services;
using Application.Services.ReleaseHealth;
using Application.Users;
using Domain.AuditLogs;
using Domain.ReleaseHealth;
using Mediator;

namespace Application.UnitTests.ReleaseHealth;

/// <summary>
/// Passes the notifications of a handler to the real audit log handler, and keeps the logs that it saves.
/// </summary>
public abstract class AuditLogTestBase
{
    // Every secret in these tests contains this text, so no log may contain it.
    protected const string Secret = "S3cr3t";

    protected static readonly Guid WorkspaceId = Guid.NewGuid();
    protected static readonly Guid OrgId = Guid.NewGuid();
    protected static readonly Guid ProjectId = Guid.NewGuid();
    protected static readonly Guid EnvId = Guid.NewGuid();
    // The ID that a new object gets when it is saved.
    protected static readonly Guid CreatedId = Guid.NewGuid();
    protected static readonly ICurrentUser User = Mock.Of<ICurrentUser>(x => x.Id == Guid.NewGuid());

    protected readonly Metric Metric = NewMetric("error_rate", "Error rate");
    protected readonly List<Metric> StoredMetrics;
    protected readonly Mock<IMetricService> Metrics = new();
    protected readonly List<AuditLog> Logs = [];
    protected readonly Mock<IPublisher> Publisher = new();

    protected static CancellationToken Token => TestContext.Current.CancellationToken;

    protected AuditLogTestBase()
    {
        // The other metric comes first, so a search with a wrong condition does not find the right metric by accident.
        StoredMetrics = [NewMetric("latency", "Latency"), Metric];
        Metrics.Setup(x => x.GetAsync(ProjectId, Metric.Id)).ReturnsAsync(Metric);
        Metrics.Setup(x => x.FindOneAsync(It.IsAny<Expression<Func<Metric, bool>>>()))
            .ReturnsAsync((Expression<Func<Metric, bool>> condition) => StoredMetrics.Find(condition.Compile().Invoke));

        var service = new Mock<IAuditLogService>();
        service.Setup(x => x.AddOneAsync(It.IsAny<AuditLog>())).Callback((AuditLog log) => Logs.Add(log));
        var handler = new OnReleaseHealthChangedHandler(service.Object);
        Publisher.Setup(x => x.Publish(It.IsAny<OnReleaseHealthChanged>(), It.IsAny<CancellationToken>()))
            .Returns((OnReleaseHealthChanged change, CancellationToken token) => handler.Handle(change, token));
    }

    protected static MetricResultContract Contract() => new()
    {
        MeasurementKind = MeasurementKinds.Count,
        Unit = new MetricUnit { Kind = MetricUnitKinds.Count }
    };

    private static Metric NewMetric(string key, string name) => new(
        ProjectId, key, name, "Failed requests", MetricCategories.Reliability, 2, "Errors", Contract(), Guid.NewGuid())
    {
        Id = Guid.NewGuid()
    };

    /// <summary>
    /// Checks that there is exactly one log with these values. An empty text means that there is no JSON.
    /// </summary>
    protected void AssertLog(
        string refType, string operation, Guid refId, Guid envId, string keyword, string before, string after)
    {
        var log = Assert.Single(Logs);

        Assert.Equal(refType, log.RefType);
        Assert.Equal(operation, log.Operation);
        Assert.Equal(refId.ToString(), log.RefId);
        Assert.Equal(WorkspaceId, log.WorkspaceId);
        Assert.Equal(OrgId, log.OrganizationId);
        Assert.Equal(envId, log.EnvId);
        Assert.Equal(keyword, log.Keyword);
        Assert.Equal(User.Id, log.CreatorId);
        AssertJson(before, log.DataChange.Previous);
        AssertJson(after, log.DataChange.Current);
        Assert.DoesNotContain(Secret, log.DataChange.Previous + log.DataChange.Current);
    }

    // Compares everything except the white space between the fields.
    protected static void AssertJson(string expected, string actual) =>
        Assert.Equal(expected == "" ? "" : JsonNode.Parse(expected)!.ToJsonString(), actual);
}
