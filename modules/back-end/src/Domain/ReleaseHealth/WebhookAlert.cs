using Domain.Environments;

namespace Domain.ReleaseHealth;

/// <summary>
/// The alert that webhooks send, with the values from when it was triggered or recovered. Webhook templates can read
/// every property here and in the records below, so only add what may be sent outside FeatBit. The trigger and the
/// recovery have the same Id, RecoveredAt is null for a trigger, and EvidenceUrl is null until there is a page that
/// shows the evaluation.
/// </summary>
public record WebhookAlert(
    Guid Id,
    DateTime TriggeredAt,
    DateTime? RecoveredAt,
    Guid MappingId,
    IdNameKeyProps Flag,
    AlertMetric Metric,
    AlertSourceBinding SourceBinding,
    AlertRule Rule,
    AlertEvaluation Evaluation,
    string EvidenceUrl)
{
    /// <summary>
    /// A metric covers the whole environment, so an alert doesn't say that the flag caused it.
    /// </summary>
    public string ObservationScope => "environment";
}

public record AlertMetric(
    Guid Id, string Key, string Name, Guid VersionId, int Version, string ResultSemantics, int FractionDigits,
    MetricResultContract ResultContract)
{
    public string UnitLabel => ResultContract.Unit.GetLabel();
}

public record AlertSourceBinding(Guid Id, int Revision, Guid MetricSourceId);

public record AlertRule(Guid Id, string Name, int Revision, string Severity, AlertCondition Condition);

public record AlertCondition(
    string Operator, double Threshold, string Reducer, int LookbackMinutes, int SustainMinutes, int RecoveryMinutes,
    int EvaluationIntervalMinutes, int WarmupMinutes, int DataDelayMinutes);

public record AlertEvaluation(
    Guid Id, DateTime CheckedAt, DateTime WindowStart, DateTime WindowEnd, int PointCount, DateTime LatestPointAt,
    double Value, string HealthStatus)
{
    public string DataStatus => "ready";
}
