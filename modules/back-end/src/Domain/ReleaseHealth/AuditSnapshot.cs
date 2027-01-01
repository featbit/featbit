#nullable enable

using System.Text.Json.Serialization;

namespace Domain.ReleaseHealth;

/// <summary>
/// What an audit log keeps of a changed object, before or after the change. Only add fields that a user can change, and
/// never a secret.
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
    public string GetKeyword() => $"{Name} {Key}".Trim();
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
