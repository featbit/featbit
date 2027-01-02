#nullable enable

using System.Text.Json.Serialization;
using Domain.FeatureFlags;
using Domain.Webhooks;

namespace Domain.ReleaseHealth;

/// <summary>
/// A related object. Its name and key are empty when the object no longer exists.
/// </summary>
public record AuditReference(Guid Id, string Name);

public record KeyedAuditReference(Guid Id, string Name, string Key) : AuditReference(Id, Name);

/// <summary>
/// What an audit log keeps of a changed object, before or after the change. Only add fields that a user can change, and
/// never a secret. An object without a name of its own has the name and key of its metric or flag.
/// </summary>
public abstract class AuditSnapshot(Guid id, string name, string? key = null)
{
    public Guid Id { get; } = id;
    public string Name { get; } = name;
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Key { get; } = key;

    /// <summary>
    /// The names and keys that a user can search the audit log by.
    /// </summary>
    public virtual string GetKeyword() => $"{Name} {Key}".Trim();
}

public class MetricAuditSnapshot(Metric metric) : AuditSnapshot(metric.Id, metric.Name, metric.Key)
{
    public string? Description { get; } = metric.Description;
    public string? Category { get; } = metric.Category;
    public int FractionDigits { get; } = metric.FractionDigits;
    public int Version { get; } = metric.GetCurrentVersion().Version;
    public string ResultSemantics { get; } = metric.GetCurrentVersion().ResultSemantics;
    public MetricResultContract ResultContract { get; } = metric.GetCurrentVersion().ResultContract;
}

public class SourceAuditSnapshot(MetricSource metricSource, DateTime? credentialChangedAt = null)
    : AuditSnapshot(metricSource.Id, metricSource.Name)
{
    public string ProviderType { get; } = metricSource.ProviderType;
    public MetricSourceSettings Settings { get; } = metricSource.Settings;
    public bool HasCredential { get; } = metricSource.Credential != null;

    /// <summary>
    /// Only set after a change that replaced or cleared the credential.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DateTime? CredentialChangedAt { get; } = credentialChangedAt;
}

public class BindingAuditSnapshot(MetricSourceBinding binding, Metric? metric, MetricSource? metricSource)
    : AuditSnapshot(binding.Id, metric?.Name ?? "", metric?.Key ?? "")
{
    public KeyedAuditReference Metric { get; } = new(binding.MetricId, metric?.Name ?? "", metric?.Key ?? "");
    public int? MetricVersion { get; } = metric?.Versions.Find(x => x.Id == binding.MetricVersionId)?.Version;
    public AuditReference MetricSource { get; } = new(binding.MetricSourceId, metricSource?.Name ?? "");
    public int Revision { get; } = binding.Revision;
    public QueryConfiguration QueryConfiguration { get; } = binding.QueryConfiguration;

    public override string GetKeyword() => $"{base.GetKeyword()} {MetricSource.Name}";
}

public class MonitorAuditSnapshot(MetricMonitor monitor, Metric? metric)
    : AuditSnapshot(monitor.Id, metric?.Name ?? "", metric?.Key ?? "")
{
    public KeyedAuditReference Metric { get; } = new(monitor.MetricId, metric?.Name ?? "", metric?.Key ?? "");
    public bool IsPaused { get; } = monitor.IsPaused;
}

public class MappingAuditSnapshot(
    FlagMetricMapping mapping, FeatureFlag flag, Metric? metric, ICollection<Webhook> webhooks)
    : AuditSnapshot(mapping.Id, flag.Name, flag.Key)
{
    public KeyedAuditReference Flag { get; } = new(flag.Id, flag.Name, flag.Key);
    public KeyedAuditReference Metric { get; } = new(mapping.MetricId, metric?.Name ?? "", metric?.Key ?? "");
    public RuleAuditSnapshot[] Rules { get; } = mapping.Rules
        .Select(rule => new RuleAuditSnapshot(rule, webhooks.FirstOrDefault(x => x.Id == rule.WebhookId)))
        .ToArray();

    public override string GetKeyword() => $"{base.GetKeyword()} {Metric.Name} {Metric.Key}";
}

public class RuleAuditSnapshot(GuardRule rule, Webhook? webhook)
{
    public Guid Id { get; } = rule.Id;
    public string Name { get; } = rule.Name;
    public string Severity { get; } = rule.Severity;
    public string Operator { get; } = rule.Operator;
    public double? Threshold { get; } = rule.Threshold;
    public string Reducer { get; } = rule.Reducer;
    public int LookbackMinutes { get; } = rule.LookbackMinutes;
    public int SustainMinutes { get; } = rule.SustainMinutes;
    public int RecoveryMinutes { get; } = rule.RecoveryMinutes;
    public int DataDelayMinutes { get; } = rule.DataDelayMinutes;
    public AuditReference Webhook { get; } = new(rule.WebhookId, webhook?.Name ?? "");
}
