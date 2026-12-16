namespace Domain.ReleaseHealth;

/// <summary>
/// A release metric: a project-wide definition of what release health observes. What one data point means is kept in
/// its <see cref="MetricVersion"/>s; the one with the highest number is the current version.
/// </summary>
public class Metric : AuditedEntity
{
    public Guid ProjectId { get; set; }

    /// <summary>
    /// Unique in the project and fixed after creation.
    /// </summary>
    public string Key { get; set; }

    public string Name { get; set; }

    public string Description { get; set; }

    /// <summary>
    /// One of <see cref="MetricCategories"/>, or null. Only for organizing and filtering metrics.
    /// </summary>
    public string Category { get; set; }

    /// <summary>
    /// The default number of decimal places shown in the UI. Doesn't change any value.
    /// </summary>
    public int FractionDigits { get; set; }

    public Metric(
        Guid projectId,
        string key,
        string name,
        string description,
        string category,
        int fractionDigits)
    {
        ProjectId = projectId;
        Key = key;
        Name = name;
        Description = description;
        Category = category;
        FractionDigits = fractionDigits;
    }

    /// <summary>
    /// Updates the fields that don't change what a data point means, so they need no new version.
    /// </summary>
    public void Update(string name, string description, string category, int fractionDigits)
    {
        Name = name;
        Description = description;
        Category = category;
        FractionDigits = fractionDigits;
        UpdatedAt = DateTime.UtcNow;
    }
}
