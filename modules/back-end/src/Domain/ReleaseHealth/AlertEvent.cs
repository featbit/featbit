using Domain.Environments;
using Domain.Webhooks;

namespace Domain.ReleaseHealth;

/// <summary>
/// The trigger or the recovery of an alert, sent to the webhook its rule selects.
/// </summary>
/// <param name="Id">The same each time this event is sent, so that a receiver can ignore duplicates.</param>
/// <param name="Resource">The environment the rule runs in, with its project and organization.</param>
/// <param name="Alert">The alert when the event happened.</param>
public record AlertEvent(Guid Id, ResourceDescriptor Resource, AlertSnapshot Alert)
{
    /// <summary>
    /// One of <see cref="WebhookEvents.AlertEvents"/>.
    /// </summary>
    public string Name => Alert.RecoveredAt == null
        ? WebhookEvents.AlertEvents.Triggered
        : WebhookEvents.AlertEvents.Recovered;

    public DateTime HappenedAt => Alert.RecoveredAt ?? Alert.TriggeredAt;

    /// <summary>
    /// Makes an example of the given event, to check a webhook's template before it is saved.
    /// </summary>
    public static AlertEvent Sample(string name)
    {
        var recovered = name == WebhookEvents.AlertEvents.Recovered;
        var triggeredAt = new DateTime(2026, 12, 25, 10, 15, 0, DateTimeKind.Utc);
        var checkedAt = recovered ? triggeredAt.AddMinutes(10) : triggeredAt;

        var resource = new ResourceDescriptor
        {
            Organization = Named("faa840c2-1553-4afc-8155-87b7a955fa91", "acme", "Acme"),
            Project = Named("85beafdf-f13c-4163-b8f5-610273a4edcb", "store", "Store"),
            Environment = Named("d7d43ae4-a395-48ce-8eb3-1367dd3df924", "prod", "Production")
        };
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
        var alert = new AlertSnapshot(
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

        return new AlertEvent(
            new Guid(recovered ? "16caf41b-cc39-493c-9091-6c38f50d2e02" : "8a42d600-ded7-4433-92ac-40ee127bf901"),
            resource, alert);

        IdNameKeyProps Named(string id, string key, string text) => new() { Id = new Guid(id), Key = key, Name = text };
    }
}
