namespace Domain.AuditLogs;

public class AuditLogRefTypes
{
    public const string FeatureFlag = nameof(FeatureFlag);

    public const string Segment = nameof(Segment);

    public const string Member = nameof(Member);

    public const string Group = nameof(Group);

    public const string Policy = nameof(Policy);

    public const string ReleaseMetric = nameof(ReleaseMetric);

    public const string ReleaseMetricSource = nameof(ReleaseMetricSource);

    public static readonly string[] All =
    [
        FeatureFlag, Segment, Member, Group, Policy, ReleaseMetric, ReleaseMetricSource
    ];

    public static bool IsDefined(string type) => All.Contains(type);
}
