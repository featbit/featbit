using System.Text.Json.Serialization;
using Domain.ReleaseHealth;

namespace Application.ReleaseHealth;

public class MetricVm
{
    public Guid Id { get; set; }

    public Guid ProjectId { get; set; }

    public string Key { get; set; }

    public string Name { get; set; }

    public string Description { get; set; }

    public string Category { get; set; }

    public int FractionDigits { get; set; }

    public MetricVersion CurrentVersion { get; set; }

    /// <summary>
    /// Every version, ordered by number. Left out of lists, which only show the current version.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ICollection<MetricVersion> Versions { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    public MetricVm()
    {
    }

    /// <param name="metric">The metric.</param>
    /// <param name="includeVersions">Whether to return every version, or only the current one.</param>
    public MetricVm(Metric metric, bool includeVersions)
    {
        Id = metric.Id;
        ProjectId = metric.ProjectId;
        Key = metric.Key;
        Name = metric.Name;
        Description = metric.Description;
        Category = metric.Category;
        FractionDigits = metric.FractionDigits;
        CurrentVersion = metric.GetCurrentVersion();
        Versions = includeVersions ? metric.Versions : null;
        CreatedAt = metric.CreatedAt;
        UpdatedAt = metric.UpdatedAt;
    }
}
