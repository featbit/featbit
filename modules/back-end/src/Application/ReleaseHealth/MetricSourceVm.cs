using Domain.ReleaseHealth;

namespace Application.ReleaseHealth;

public class MetricSourceVm
{
    public Guid Id { get; set; }

    public Guid EnvId { get; set; }

    public string Name { get; set; }

    public string ProviderType { get; set; }

    public MetricSourceSettings Settings { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    public MetricSourceVm()
    {
    }

    public MetricSourceVm(MetricSource metricSource)
    {
        Id = metricSource.Id;
        EnvId = metricSource.EnvId;
        Name = metricSource.Name;
        ProviderType = metricSource.ProviderType;
        Settings = metricSource.Settings;
        CreatedAt = metricSource.CreatedAt;
        UpdatedAt = metricSource.UpdatedAt;
    }
}
