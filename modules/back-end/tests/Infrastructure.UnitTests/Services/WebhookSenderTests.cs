using System.Linq.Expressions;
using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using Application.Services;
using Domain.ReleaseHealth;
using Domain.Webhooks;
using Infrastructure.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace Infrastructure.UnitTests.Services;

public class WebhookSenderTests
{
    private const string Triggered = WebhookEvents.AlertEvents.Triggered;
    private const string Recovered = WebhookEvents.AlertEvents.Recovered;

    private readonly Receiver _receiver = new();
    private readonly List<WebhookDelivery> _logs = [];
    private Webhook _webhook = NewWebhook();

    /// <summary>
    /// Every unit a metric can have, with both severities and both events: 104 cases.
    /// </summary>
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

        return from name in WebhookEvents.AlertEvents.All
            from severity in new[] { "warning", "critical" }
            from u in units
            select new TheoryDataRow<string, string, string, string, string>(name, severity, u.Kind, u.Unit, u.Label);

        string Unit(string kind, string? scale = null, string? @base = null, string? numerator = null, string? per = null) =>
            JsonSerializer.Serialize(new { kind, scale, @base, numerator, per });
    }

    /// <summary>
    /// The expected payload is the specification's sample with only the unit, label, severity and rule name replaced.
    /// </summary>
    [Theory]
    [MemberData(nameof(AlertCases))]
    public async Task SendAsync_DefaultTemplate_SendsTheSpecifiedPayload(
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
        var sample = AlertEvent.Sample(name);
        var alert = sample.Alert with
        {
            Metric = sample.Alert.Metric with { ResultContract = contract },
            Rule = sample.Alert.Rule with { Severity = severity, Name = ruleName },
            Evaluation = sample.Alert.Evaluation with { HealthStatus = healthStatus }
        };

        var result = await SendAsync(sample with { Alert = alert });

        Assert.Equal(AlertDeliveryStatuses.Succeeded, result.Status);
        var actual = JsonNode.Parse(Assert.Single(_receiver.Requests).Body)!;
        Assert.True(JsonNode.DeepEquals(expected, actual), actual.ToJsonString());
    }

    [Theory]
    [InlineData("organization", AlertDeliveryStatuses.Unavailable, AlertDeliveryReasons.WebhookNotFound)]
    [InlineData("disabled", AlertDeliveryStatuses.Unavailable, AlertDeliveryReasons.WebhookDisabled)]
    [InlineData("scope", AlertDeliveryStatuses.Unavailable, AlertDeliveryReasons.OutOfScope)]
    [InlineData("flag events only", AlertDeliveryStatuses.Unavailable, AlertDeliveryReasons.NoAlertEvents)]
    [InlineData("other alert event", AlertDeliveryStatuses.Skipped, AlertDeliveryReasons.NotSubscribed)]
    [InlineData("empty payload", AlertDeliveryStatuses.Skipped, AlertDeliveryReasons.EmptyPayload)]
    public async Task SendAsync_WebhookCannotReceiveIt_SendsNothing(string change, string status, string reason)
    {
        _webhook.PreventEmptyPayloads = true;
        switch (change)
        {
            case "organization": _webhook.OrgId = Guid.NewGuid(); break;
            case "disabled": _webhook.IsActive = false; break;
            case "scope": _webhook.Scopes = [_webhook.Scopes[0].Split('/')[0] + "/" + Guid.NewGuid()]; break;
            case "flag events only": _webhook.Events = [WebhookEvents.FlagEvents.Created]; break;
            case "other alert event": _webhook.Events = [Recovered]; break;
            case "empty payload": _webhook.PayloadTemplate = "{}"; break;
        }

        var result = await SendAsync(AlertEvent.Sample(Triggered));

        Assert.Equal((status, reason, null), (result.Status, result.Reason, result.DeliveryId));
        Assert.Empty(_receiver.Requests);
        Assert.Empty(_logs);
    }

    [Theory]
    [InlineData("{ \"token\": \"secret\" {{#if}}")] // doesn't compile
    [InlineData("{ \"token\": secret }")] // not JSON
    [InlineData("[]")] // not an object
    public async Task SendAsync_InvalidTemplate_LogsTheTimeWithoutTheTemplate(string template)
    {
        _webhook.PayloadTemplate = template;

        var result = await SendAsync(AlertEvent.Sample(Triggered));

        Assert.Equal(AlertDeliveryReasons.InvalidTemplate, result.Reason);
        Assert.Empty(_receiver.Requests);
        var log = Assert.Single(_logs);
        Assert.NotEqual(default, log.StartedAt);
        Assert.DoesNotContain("secret", JsonSerializer.Serialize(log));
    }

    [Fact]
    public async Task SendAsync_SecretChangesBeforeTheRetry_SendsTheSameEventAndHidesCredentialsInTheLogs()
    {
        _receiver.FailFirst = () => _webhook = NewWebhook(secret: "new-secret");

        var result = await SendAsync(AlertEvent.Sample(Triggered));

        Assert.Equal((AlertDeliveryStatuses.Succeeded, 2), (result.Status, result.AttemptedAt.Length));
        var (first, second) = (_receiver.Requests[0], _receiver.Requests[1]);
        Assert.Equal(first.Body, second.Body);
        Assert.Equal(result.DeliveryId.ToString(), first.Headers[WebhookHeaders.Delivery]);
        Assert.Equal(result.DeliveryId.ToString(), second.Headers[WebhookHeaders.Delivery]);
        Assert.NotEqual(first.Headers[WebhookHeaders.Signature], second.Headers[WebhookHeaders.Signature]);

        Assert.Equal(2, _logs.Count);
        var log = JsonSerializer.SerializeToNode(_logs[0].Request)!;
        Assert.Equal("https://hooks.example.com/***", (string?)log["url"]);
        Assert.Equal("***", (string?)log["headers"]!["Authorization"]);
        Assert.Equal("***", (string?)log["headers"]![WebhookHeaders.Signature]);
        Assert.Equal(Triggered, (string?)log["headers"]![WebhookHeaders.Event]);
    }

    [Fact]
    public async Task SendAsync_UrlChangesBeforeTheRetry_Stops()
    {
        _receiver.FailFirst = () => _webhook = NewWebhook(url: "https://other.example.com");

        var (status, reason, _, attemptedAt) = await SendAsync(AlertEvent.Sample(Triggered));

        Assert.Equal((AlertDeliveryStatuses.Unavailable, AlertDeliveryReasons.EndpointChanged), (status, reason));
        Assert.Single(attemptedAt);
        Assert.Single(_receiver.Requests);
    }

    private static Webhook NewWebhook(string url = "https://hooks.example.com/token?key=1", string secret = "secret")
    {
        var resource = AlertEvent.Sample(Triggered).Resource;
        return new Webhook(
            resource.Organization.Id, "webhook", [$"{resource.Project.Id}/{resource.Environment.Id}"], url,
            WebhookEvents.AlertEvents.All, [new("Authorization", "Bearer token")], PayloadTemplateType.Default,
            DefaultTemplate, secret, true, false, Guid.Empty);
    }

    private Task<AlertDelivery> SendAsync(AlertEvent alert)
    {
        var service = new Mock<IWebhookService>();
        service.Setup(x => x.FindOneAsync(It.IsAny<Expression<Func<Webhook, bool>>>()))
            .ReturnsAsync((Expression<Func<Webhook, bool>> match) => match.Compile()(_webhook) ? _webhook : null);
        service.Setup(x => x.AddDeliveryAsync(It.IsAny<WebhookDelivery>())).Callback<WebhookDelivery>(_logs.Add);

        var sender = new WebhookSender(new HttpClient(_receiver), service.Object, NullLogger<WebhookSender>.Instance);
        return sender.SendAsync(_webhook.Id, alert);
    }

    private sealed class Receiver : HttpMessageHandler
    {
        public List<(Dictionary<string, string> Headers, string Body)> Requests { get; } = [];

        /// <summary>When set, the first request fails after running this.</summary>
        public Action? FailFirst { get; set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            var headers = request.Headers.ToDictionary(x => x.Key, x => x.Value.Single());
            Requests.Add((headers, await request.Content!.ReadAsStringAsync(token)));

            var status = FailFirst == null ? HttpStatusCode.OK : HttpStatusCode.InternalServerError;
            FailFirst?.Invoke();
            FailFirst = null;
            return new HttpResponseMessage(status);
        }
    }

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
