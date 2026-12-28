using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using Application.Services;
using Domain.Environments;
using Domain.ReleaseHealth;
using Domain.Webhooks;
using Infrastructure.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace Infrastructure.UnitTests.Services.ReleaseHealth;

public class AlertWebhookTests
{
    private const string Triggered = WebhookEvents.AlertEvents.Triggered;
    private const string Recovered = WebhookEvents.AlertEvents.Recovered;

    private static readonly Guid WebhookId = Guid.NewGuid();

    private static readonly ResourceDescriptor Resource = new()
    {
        Organization = Named("faa840c2-1553-4afc-8155-87b7a955fa91", "acme", "Acme"),
        Project = Named("85beafdf-f13c-4163-b8f5-610273a4edcb", "store", "Store"),
        Environment = Named("d7d43ae4-a395-48ce-8eb3-1367dd3df924", "prod", "Production")
    };

    private readonly Receiver _receiver = new();
    private readonly Webhook _webhook = NewWebhook(WebhookId);

    // every unit a metric can have, with both severities and both events: 104 cases
    public static IEnumerable<TheoryDataRow<string, string, string, string, string>> AlertCases()
    {
        (string Kind, string Unit, string Label)[] units =
        [
            ("gauge", Unit("count"), "count"),
            ("count", Unit("count"), "count"),
            ("gauge", Unit("percent", scale: "zero_to_one_hundred"), "%"),
            ("ratio", Unit("percent", scale: "zero_to_one_hundred"), "%"),
            ("gauge", Unit("ratio", scale: "zero_to_one"), "ratio"),
            ("ratio", Unit("ratio", scale: "zero_to_one"), "ratio"),
            ("gauge", Unit("duration", @base: "millisecond"), "ms"),
            ("gauge", Unit("data", @base: "byte"), "B"),
            ..from numerator in new[] { "events", "requests", "errors", "operations", "items", "bytes" }
            from period in new[] { ("second", "s"), ("minute", "min"), ("hour", "h") }
            select ("rate", Unit("rate", numerator: numerator, per: period.Item1), $"{numerator}/{period.Item2}")
        ];

        return from name in new[] { Triggered, Recovered }
            from severity in new[] { "warning", "critical" }
            from u in units
            select new TheoryDataRow<string, string, string, string, string>(name, severity, u.Kind, u.Unit, u.Label);

        string Unit(string kind, string? scale = null, string? @base = null, string? numerator = null, string? per = null) =>
            JsonSerializer.Serialize(new { kind, scale, @base, numerator, per });
    }

    // the expected payload is the specification's sample with only the unit, label, severity and rule name replaced
    [Theory]
    [MemberData(nameof(AlertCases))]
    public async Task HandleAsync_Alert_SendsTheSpecifiedPayload(
        string name, string severity, string measurementKind, string unit, string label)
    {
        const string ruleName = "\"a\"\n\\b \u9519\u8bef {{events}}";
        var healthStatus = name == Triggered ? severity : "healthy";

        var expected = JsonNode.Parse(name == Triggered ? TriggeredPayload : RecoveredPayload)!;
        var expectedAlert = expected["data"]!["object"]!;
        expectedAlert["metric"]!["unitLabel"] = label;
        expectedAlert["metric"]!["resultContract"]!["measurementKind"] = measurementKind;
        expectedAlert["metric"]!["resultContract"]!["unit"] = JsonNode.Parse(unit);
        expectedAlert["rule"]!["severity"] = severity;
        expectedAlert["rule"]!["name"] = ruleName;
        expectedAlert["evaluation"]!["healthStatus"] = healthStatus;

        var input = JsonSerializer.Deserialize<MetricUnit>(unit, JsonSerializerOptions.Web)!;
        var contract = new MetricResultContract
        {
            MeasurementKind = measurementKind,
            Unit = new MetricUnit { Kind = input.Kind, Numerator = input.Numerator, Per = input.Per }
        }.Normalize();
        var sample = Sample(name);
        var alert = sample with
        {
            Metric = sample.Metric with { ResultContract = contract },
            Rule = sample.Rule with { Severity = severity, Name = ruleName },
            Evaluation = sample.Evaluation with { HealthStatus = healthStatus }
        };

        await HandleAsync(name, alert);

        Assert.True(_webhook.LastDelivery.Success);
        var actual = JsonNode.Parse(Assert.Single(_receiver.Bodies))!;
        Assert.True(JsonNode.DeepEquals(expected, actual), actual.ToJsonString());
    }

    [Theory]
    [InlineData("another webhook")]
    [InlineData("disabled")]
    [InlineData("another environment")]
    public async Task HandleAsync_AlertWebhookIsNotAvailable_SendsNothing(string reason)
    {
        switch (reason)
        {
            case "another webhook": _webhook.Id = Guid.NewGuid(); break;
            case "disabled": _webhook.IsActive = false; break;
            case "another environment": _webhook.Scopes = [$"{Resource.Project.Id}/{Guid.NewGuid()}"]; break;
        }

        await HandleAsync(Triggered, Sample(Triggered));

        Assert.Empty(_receiver.Bodies);
        Assert.Null(_webhook.LastDelivery);
    }

    private async Task HandleAsync(string name, WebhookAlert alert)
    {
        var environments = new Mock<IEnvironmentService>();
        environments.Setup(x => x.GetResourceDescriptorAsync(Resource.Environment.Id)).ReturnsAsync(Resource);

        // another webhook with the same scope and events must never get the alert
        var service = new Mock<IWebhookService>();
        service.Setup(x => x.GetByEventsAsync(Resource.Organization.Id, new[] { name }))
            .ReturnsAsync([NewWebhook(Guid.NewGuid()), _webhook]);

        var sender = new WebhookSender(new HttpClient(_receiver), service.Object, NullLogger<WebhookSender>.Instance);
        var handler = new WebhookHandler(
            service.Object, sender, environments.Object, Mock.Of<IUserService>(), Mock.Of<ISegmentService>());
        var eventId = new Guid(
            name == Triggered ? "8a42d600-ded7-4433-92ac-40ee127bf901" : "16caf41b-cc39-493c-9091-6c38f50d2e02");
        await handler.HandleAsync(Resource.Environment.Id, alert, eventId, WebhookId);
    }

    private static Webhook NewWebhook(Guid id)
    {
        return new Webhook(
            Resource.Organization.Id, "webhook", [$"{Resource.Project.Id}/{Resource.Environment.Id}"],
            "https://hooks.example.com", [Triggered, Recovered], [], PayloadTemplateType.Default, DefaultTemplate, "secret",
            true, false, Guid.Empty) { Id = id };
    }

    private sealed class Receiver : HttpMessageHandler
    {
        public List<string> Bodies { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            Bodies.Add(await request.Content!.ReadAsStringAsync(token));
            return new HttpResponseMessage(HttpStatusCode.OK);
        }
    }

    private static WebhookAlert Sample(string name)
    {
        var recovered = name == Recovered;
        var triggeredAt = new DateTime(2026, 12, 25, 10, 15, 0, DateTimeKind.Utc);
        var checkedAt = recovered ? triggeredAt.AddMinutes(10) : triggeredAt;

        var metric = new AlertMetric(
            new Guid("800937cf-a377-47fd-ae4c-b82dd2ea675b"),
            "checkout-error-rate",
            "Checkout error rate",
            VersionId: new Guid("7c1f6c0e-5a0b-4a57-9d3e-0f6f3f1c2b8a"),
            Version: 2,
            "Percentage of checkout requests that failed in each minute",
            FractionDigits: 2,
            new MetricResultContract
            {
                MeasurementKind = MeasurementKinds.Ratio,
                Unit = new MetricUnit { Kind = MetricUnitKinds.Percent }
            }.Normalize());
        var condition = new AlertCondition(
            ">", Threshold: 2, "average", LookbackMinutes: 5, SustainMinutes: 5, RecoveryMinutes: 3,
            EvaluationIntervalMinutes: 1, WarmupMinutes: 0, DataDelayMinutes: 1);
        var evaluation = new AlertEvaluation(
            new Guid(recovered ? "6b05a38a-cbeb-4d38-8545-a8910ebc439a" : "8393c051-0d36-4f26-a478-9dcf878b7a01"),
            checkedAt,
            WindowStart: checkedAt.AddMinutes(-6),
            WindowEnd: checkedAt.AddMinutes(-1),
            PointCount: 6,
            LatestPointAt: checkedAt.AddMinutes(-1),
            Value: recovered ? 0.8 : 2.604,
            HealthStatus: recovered ? "healthy" : "warning");
        return new WebhookAlert(
            new Guid("4e0ad5e6-c22b-4288-a479-b85d4042b4d3"),
            triggeredAt,
            RecoveredAt: recovered ? checkedAt : null,
            MappingId: new Guid("750938d3-124d-4266-b236-0e9eef312b16"),
            Named("28a0c882-fc6e-46d0-9d25-73a15a03ccae", "checkout-v2", "Checkout v2"),
            metric,
            new AlertSourceBinding(
                new Guid("01a2accb-7226-7e53-ab99-31fa586340d6"), 2, new Guid("d99c2e36-eb5d-47d7-9c74-7bb0905b64e4")),
            new AlertRule(new Guid("5d73be39-3264-447d-a621-9156907e5c65"), "Checkout above 2%", 3, "warning",
                condition),
            evaluation, EvidenceUrl: null);
    }

    private static IdNameKeyProps Named(string id, string key, string name) =>
        new() { Id = new Guid(id), Key = key, Name = name };

    private const string DefaultTemplate =
        """
        {
          "event": {{json events}},
          "eventId": {{json eventId}},
          "isTest": {{json isTest}},
          "operator": {{json operator}},
          "happenedAt": {{json happenedAt}},
          "changes": {{json changes}},
          "organization": {{json organization}},
          "project": {{json project}},
          "environment": {{json environment}},
          "data": {{json data}}
        }
        """;

    // the two samples in payload-template.md of the specification
    private const string TriggeredPayload =
        """
        {"event": "alert.triggered", "eventId": "8a42d600-ded7-4433-92ac-40ee127bf901", "isTest": false,
        "operator": "System", "happenedAt": "2026-12-25T10:15:00Z", "changes": [],
        "organization": {"id": "faa840c2-1553-4afc-8155-87b7a955fa91", "name": "Acme"},
        "project": {"id": "85beafdf-f13c-4163-b8f5-610273a4edcb", "key": "store", "name": "Store"},
        "environment": {"id": "d7d43ae4-a395-48ce-8eb3-1367dd3df924", "key": "prod", "name": "Production"},
        "data": {"kind": "alert", "object": {"id": "4e0ad5e6-c22b-4288-a479-b85d4042b4d3",
        "triggeredAt": "2026-12-25T10:15:00Z", "recoveredAt": null,
        "mappingId": "750938d3-124d-4266-b236-0e9eef312b16", "observationScope": "environment",
        "flag": {"id": "28a0c882-fc6e-46d0-9d25-73a15a03ccae", "key": "checkout-v2", "name": "Checkout v2"},
        "metric": {"id": "800937cf-a377-47fd-ae4c-b82dd2ea675b", "key": "checkout-error-rate",
        "name": "Checkout error rate", "versionId": "7c1f6c0e-5a0b-4a57-9d3e-0f6f3f1c2b8a", "version": 2,
        "resultSemantics": "Percentage of checkout requests that failed in each minute", "fractionDigits": 2,
        "unitLabel": "%", "resultContract": {"schemaVersion": 1, "resultKind": "numeric_time_series",
        "cardinality": "single", "measurementKind": "ratio", "unit": {"kind": "percent",
        "scale": "zero_to_one_hundred", "base": null, "numerator": null, "per": null},
        "constraints": {"minimum": null, "maximum": null, "allowNaN": false, "allowInfinity": false}}},
        "sourceBinding": {"id": "01a2accb-7226-7e53-ab99-31fa586340d6", "revision": 2,
        "metricSourceId": "d99c2e36-eb5d-47d7-9c74-7bb0905b64e4"},
        "rule": {"id": "5d73be39-3264-447d-a621-9156907e5c65", "name": "Checkout above 2%", "revision": 3,
        "severity": "warning", "condition": {"operator": ">", "threshold": 2, "reducer": "average",
        "lookbackMinutes": 5, "sustainMinutes": 5, "recoveryMinutes": 3, "evaluationIntervalMinutes": 1,
        "warmupMinutes": 0, "dataDelayMinutes": 1}}, "evaluation": {"id": "8393c051-0d36-4f26-a478-9dcf878b7a01",
        "checkedAt": "2026-12-25T10:15:00Z", "windowStart": "2026-12-25T10:09:00Z",
        "windowEnd": "2026-12-25T10:14:00Z", "pointCount": 6, "latestPointAt": "2026-12-25T10:14:00Z", "value": 2.604,
        "dataStatus": "ready", "healthStatus": "warning"}, "evidenceUrl": null}}}
        """;

    private const string RecoveredPayload =
        """
        {"event": "alert.recovered", "eventId": "16caf41b-cc39-493c-9091-6c38f50d2e02", "isTest": false,
        "operator": "System", "happenedAt": "2026-12-25T10:25:00Z", "changes": [],
        "organization": {"id": "faa840c2-1553-4afc-8155-87b7a955fa91", "name": "Acme"},
        "project": {"id": "85beafdf-f13c-4163-b8f5-610273a4edcb", "key": "store", "name": "Store"},
        "environment": {"id": "d7d43ae4-a395-48ce-8eb3-1367dd3df924", "key": "prod", "name": "Production"},
        "data": {"kind": "alert", "object": {"id": "4e0ad5e6-c22b-4288-a479-b85d4042b4d3",
        "triggeredAt": "2026-12-25T10:15:00Z", "recoveredAt": "2026-12-25T10:25:00Z",
        "mappingId": "750938d3-124d-4266-b236-0e9eef312b16", "observationScope": "environment",
        "flag": {"id": "28a0c882-fc6e-46d0-9d25-73a15a03ccae", "key": "checkout-v2", "name": "Checkout v2"},
        "metric": {"id": "800937cf-a377-47fd-ae4c-b82dd2ea675b", "key": "checkout-error-rate",
        "name": "Checkout error rate", "versionId": "7c1f6c0e-5a0b-4a57-9d3e-0f6f3f1c2b8a", "version": 2,
        "resultSemantics": "Percentage of checkout requests that failed in each minute", "fractionDigits": 2,
        "unitLabel": "%", "resultContract": {"schemaVersion": 1, "resultKind": "numeric_time_series",
        "cardinality": "single", "measurementKind": "ratio", "unit": {"kind": "percent",
        "scale": "zero_to_one_hundred", "base": null, "numerator": null, "per": null},
        "constraints": {"minimum": null, "maximum": null, "allowNaN": false, "allowInfinity": false}}},
        "sourceBinding": {"id": "01a2accb-7226-7e53-ab99-31fa586340d6", "revision": 2,
        "metricSourceId": "d99c2e36-eb5d-47d7-9c74-7bb0905b64e4"},
        "rule": {"id": "5d73be39-3264-447d-a621-9156907e5c65", "name": "Checkout above 2%", "revision": 3,
        "severity": "warning", "condition": {"operator": ">", "threshold": 2, "reducer": "average",
        "lookbackMinutes": 5, "sustainMinutes": 5, "recoveryMinutes": 3, "evaluationIntervalMinutes": 1,
        "warmupMinutes": 0, "dataDelayMinutes": 1}}, "evaluation": {"id": "6b05a38a-cbeb-4d38-8545-a8910ebc439a",
        "checkedAt": "2026-12-25T10:25:00Z", "windowStart": "2026-12-25T10:19:00Z",
        "windowEnd": "2026-12-25T10:24:00Z", "pointCount": 6, "latestPointAt": "2026-12-25T10:24:00Z", "value": 0.8,
        "dataStatus": "ready", "healthStatus": "healthy"}, "evidenceUrl": null}}}
        """;
}
