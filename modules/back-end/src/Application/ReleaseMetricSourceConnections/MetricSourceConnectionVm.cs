using System.Text.Json;
using Domain.ReleaseMetricSourceConnections;

namespace Application.ReleaseMetricSourceConnections;

public class MetricSourceConnectionVm
{
    public Guid Id { get; set; }

    public Guid EnvId { get; set; }

    public string Name { get; set; }

    public string ProviderType { get; set; }

    public JsonElement ProviderConfig { get; set; }

    public JsonElement Authentication { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    public MetricSourceConnectionVm()
    {
    }

    public MetricSourceConnectionVm(ReleaseMetricSourceConnection connection)
    {
        Id = connection.Id;
        EnvId = connection.EnvId;
        Name = connection.Name;
        ProviderType = connection.ProviderType;
        ProviderConfig = connection.ConnectionConfiguration.ProviderConfig;
        Authentication = connection.ConnectionConfiguration.Authentication;
        CreatedAt = connection.CreatedAt;
        UpdatedAt = connection.UpdatedAt;
    }
}
