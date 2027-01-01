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

    public const string ReleaseMetricBinding = nameof(ReleaseMetricBinding);

    public const string ReleaseMetricMonitor = nameof(ReleaseMetricMonitor);

    public const string FlagReleaseMetric = nameof(FlagReleaseMetric);

    // Release metrics belong to the project of the environment.
    public static readonly string[] EnvironmentTypes =
    [
        FeatureFlag, Segment, ReleaseMetric, ReleaseMetricSource, ReleaseMetricBinding, ReleaseMetricMonitor,
        FlagReleaseMetric
    ];

    public static readonly string[] All = [..EnvironmentTypes, Member, Group, Policy];

    public static bool IsDefined(string type) => All.Contains(type);
}
