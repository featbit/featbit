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

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    public MetricVm()
    {
    }

    public MetricVm(Metric metric)
    {
        Id = metric.Id;
        ProjectId = metric.ProjectId;
        Key = metric.Key;
        Name = metric.Name;
        Description = metric.Description;
        Category = metric.Category;
        FractionDigits = metric.FractionDigits;
        CreatedAt = metric.CreatedAt;
        UpdatedAt = metric.UpdatedAt;
    }
}
