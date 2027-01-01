using Application.ReleaseHealth;
using Domain.ReleaseHealth;

namespace Application.UnitTests.ReleaseHealth;

public class MetricAuditTests : AuditLogTestBase
{
    [Fact]
    public async Task Create_RecordsTheNewMetric()
    {
        await CreateAsync(Payload());

        AssertLog(
            "ReleaseMetric", "Create", CreatedId, ProjectId, "Error rate error_rate",
            before: "",
            after: MetricJson(CreatedId));
    }

    [Fact]
    public async Task Create_WithoutDescriptionAndCategory_RecordsThemAsNull()
    {
        var payload = Payload();
        payload.Description = null;
        payload.Category = null;

        await CreateAsync(payload);

        AssertLog(
            "ReleaseMetric", "Create", CreatedId, ProjectId, "Error rate error_rate",
            before: "",
            after: MetricJson(CreatedId).Replace("\"Failed requests\"", "null").Replace("\"reliability\"", "null"));
    }

    [Fact]
    public async Task Update_RecordsTheMetricBeforeAndAfter()
    {
        await UpdateAsync(Payload("Error count", "Errors in 1 minute"));

        AssertLog(
            "ReleaseMetric", "Update", Metric.Id, ProjectId, "Error count error_rate",
            before: MetricJson(Metric.Id),
            after: MetricJson(Metric.Id, "Error count", version: 2, "Errors in 1 minute"));
    }

    [Fact]
    public async Task Update_WithTheSameValues_RecordsNothing()
    {
        await UpdateAsync(Payload());

        Assert.Empty(Logs);
    }

    [Fact]
    public async Task Update_WhenTheSaveFails_RecordsNothing()
    {
        Metrics.Setup(x => x.UpdateAsync(Metric)).ThrowsAsync(new TimeoutException());

        await Assert.ThrowsAsync<TimeoutException>(() => UpdateAsync(Payload("Error count")));

        Assert.Empty(Logs);
    }

    [Fact]
    public async Task Delete_RecordsTheRemovedMetric()
    {
        await DeleteAsync();

        AssertLog(
            "ReleaseMetric", "Remove", Metric.Id, ProjectId, "Error rate error_rate",
            before: MetricJson(Metric.Id),
            after: "");
    }

    [Fact]
    public async Task Delete_WhenTheSaveFails_RecordsNothing()
    {
        Metrics.Setup(x => x.DeleteOneAsync(Metric.Id)).ThrowsAsync(new TimeoutException());

        await Assert.ThrowsAsync<TimeoutException>(DeleteAsync);

        Assert.Empty(Logs);
    }

    private async Task CreateAsync(CreateMetricPayload payload)
    {
        Metrics.Setup(x => x.AddOneAsync(It.IsAny<Metric>())).Callback((Metric metric) => metric.Id = CreatedId);

        await new CreateMetricHandler(Metrics.Object, User, Publisher.Object)
            .Handle(new CreateMetric(WorkspaceId, OrgId, ProjectId, payload), Token);
    }

    private async Task UpdateAsync(MetricPayload payload) =>
        await new UpdateMetricHandler(Metrics.Object, User, Publisher.Object)
            .Handle(new UpdateMetric(WorkspaceId, OrgId, ProjectId, Metric.Id, payload), Token);

    private async Task DeleteAsync() =>
        await new DeleteMetricHandler(Metrics.Object, User, Publisher.Object).Handle(
            new DeleteMetric { WorkspaceId = WorkspaceId, OrgId = OrgId, ProjectId = ProjectId, Id = Metric.Id }, Token);

    // Without arguments, this has the values of the stored metric.
    private static CreateMetricPayload Payload(string name = "Error rate", string resultSemantics = "Errors") => new()
    {
        Key = "error_rate",
        Name = name,
        Description = "Failed requests",
        Category = MetricCategories.Reliability,
        FractionDigits = 2,
        ResultSemantics = resultSemantics,
        ResultContract = Contract()
    };

    private static string MetricJson(
        Guid id, string name = "Error rate", int version = 1, string resultSemantics = "Errors") => $$"""
        {
          "description": "Failed requests",
          "category": "reliability",
          "fractionDigits": 2,
          "version": {{version}},
          "resultSemantics": "{{resultSemantics}}",
          "resultContract": {
            "schemaVersion": 1,
            "resultKind": "numeric_time_series",
            "cardinality": "single",
            "measurementKind": "count",
            "unit": { "kind": "count", "scale": null, "base": null, "numerator": null, "per": null },
            "constraints": { "minimum": null, "maximum": null, "allowNaN": false, "allowInfinity": false }
          },
          "id": "{{id}}",
          "name": "{{name}}",
          "key": "error_rate"
        }
        """;
}
