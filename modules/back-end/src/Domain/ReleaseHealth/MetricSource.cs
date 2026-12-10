namespace Domain.ReleaseHealth;

public class MetricSource : AuditedEntity
{
    public Guid EnvId { get; set; }
    public string Name { get; set; }
    public string ProviderType { get; set; }

    public MetricSource(Guid envId, string name, string providerType)
    {
        Id = Guid.NewGuid();
        EnvId = envId;
        Name = name;
        ProviderType = providerType;
    }

    public void Update(string name, string providerType)
    {
        Name = name;
        ProviderType = providerType;
        UpdatedAt = DateTime.UtcNow;
    }
}
