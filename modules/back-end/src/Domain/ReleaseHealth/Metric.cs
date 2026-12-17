namespace Domain.ReleaseHealth;

/// <summary>
/// A release metric: a project-wide definition of what release health observes.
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

    public Metric()
    {
    }

    public Metric(Guid projectId, string key, string name, string description, string category, int fractionDigits)
    {
        ProjectId = projectId;
        Key = key;
        Name = name;
        Description = description;
        Category = category;
        FractionDigits = fractionDigits;
    }

    public void Update(string name, string description, string category, int fractionDigits)
    {
        Name = name;
        Description = description;
        Category = category;
        FractionDigits = fractionDigits;
        UpdatedAt = DateTime.UtcNow;
    }
}
