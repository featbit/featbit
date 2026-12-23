using System.Text.Json.Serialization;

namespace Domain.ReleaseHealth;

/// <summary>
/// A release metric: a project-wide definition of what release health observes. What one data point means is kept in
/// its <see cref="MetricVersion"/>s, stored in the same row; <see cref="CurrentVersionId"/> names the latest one.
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

    /// <summary>
    /// The id of the latest version, the one in use.
    /// </summary>
    public Guid CurrentVersionId { get; set; }

    /// <summary>
    /// Every version, ordered by number.
    /// </summary>
    public List<MetricVersion> Versions { get; set; } = [];

    /// <summary>
    /// Postgres <c>xmin</c> system column, used as the optimistic concurrency token, so a racing update fails instead of
    /// dropping the version another update added. It is a real property rather than an EF shadow property because the
    /// DbContext queries with no tracking, and shadow values only live on a tracking entry - they would be lost before
    /// the update. Unused by the Mongo provider.
    /// </summary>
    [JsonIgnore]
    public uint Xmin { get; private set; }

    public Metric()
    {
    }

    /// <summary>
    /// Makes the metric with its first version.
    /// </summary>
    public Metric(
        Guid projectId,
        string key,
        string name,
        string description,
        string category,
        int fractionDigits,
        string resultSemantics,
        MetricResultContract resultContract,
        Guid creatorId)
    {
        ProjectId = projectId;
        Key = key;
        Name = name;
        Description = description;
        Category = category;
        FractionDigits = fractionDigits;

        AddVersion(resultSemantics, resultContract, creatorId);
    }

    public MetricVersion GetCurrentVersion()
    {
        return Versions.Single(x => x.Id == CurrentVersionId);
    }

    /// <summary>
    /// The version an environment uses: the latest one it has a source binding for, or null when it has none. A new
    /// version is only used once the environment has saved a binding for it.
    /// </summary>
    /// <param name="boundVersionIds">The versions the environment has a source binding for.</param>
    public MetricVersion GetVersionInUse(ICollection<Guid> boundVersionIds)
    {
        return Versions.LastOrDefault(x => boundVersionIds.Contains(x.Id));
    }

    /// <summary>
    /// Sets the fields, and adds the next version, made current, when the result semantics or the contract differ from
    /// the current version. The other fields need no new version.
    /// </summary>
    public void Update(
        string name,
        string description,
        string category,
        int fractionDigits,
        string resultSemantics,
        MetricResultContract resultContract,
        Guid operatorId)
    {
        Name = name;
        Description = description;
        Category = category;
        FractionDigits = fractionDigits;

        if (!GetCurrentVersion().HasSameResult(resultSemantics, resultContract))
        {
            AddVersion(resultSemantics, resultContract, operatorId);
        }

        UpdatedAt = DateTime.UtcNow;
    }

    private void AddVersion(string resultSemantics, MetricResultContract resultContract, Guid creatorId)
    {
        var version = new MetricVersion(Versions.Count + 1, resultSemantics, resultContract, creatorId);
        Versions.Add(version);
        CurrentVersionId = version.Id;
    }
}
