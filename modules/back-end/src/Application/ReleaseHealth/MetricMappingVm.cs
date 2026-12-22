using Domain.ReleaseHealth;

namespace Application.ReleaseHealth;

public class MetricMappingVm
{
    public Guid Id { get; set; }
    public Guid EnvId { get; set; }
    public Guid FlagId { get; set; }
    public Guid MetricId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    public MetricMappingVm()
    {
    }

    public MetricMappingVm(FlagMetricMapping mapping)
    {
        Id = mapping.Id;
        EnvId = mapping.EnvId;
        FlagId = mapping.FlagId;
        MetricId = mapping.MetricId;
        CreatedAt = mapping.CreatedAt;
        UpdatedAt = mapping.UpdatedAt;
    }
}
