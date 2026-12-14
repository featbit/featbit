namespace Domain.ReleaseHealth;

public class MetricSource : AuditedEntity
{
    public Guid EnvId { get; set; }
    public string Name { get; set; }
    public string ProviderType { get; set; }
    public MetricSourceSettings Settings { get; set; }

    /// <summary>
    /// The provider's secrets, such as a password, bearer token or client secret. Never returned by the API.
    /// Stored as plain JSON for now; encrypting it is planned for a later PR.
    /// </summary>
    public MetricSourceCredential Credential { get; set; }

    public MetricSource(
        Guid envId,
        string name,
        string providerType,
        MetricSourceSettings settings,
        MetricSourceCredential credential)
    {
        EnvId = envId;
        Name = name;
        ProviderType = providerType;
        Settings = settings;
        Credential = credential;
    }

    /// <summary>
    /// Updates the metric source. A null <paramref name="credential"/> keeps the stored credential,
    /// because the API never returns it for clients to send back. A credential belongs to one provider,
    /// so it is cleared when the provider type changes without a new one.
    /// </summary>
    /// <returns>Whether the credential was replaced or cleared; false when the stored one is kept.</returns>
    public bool Update(
        string name,
        string providerType,
        MetricSourceSettings settings,
        MetricSourceCredential credential)
    {
        var credentialChanged = credential != null || providerType != ProviderType;
        if (credentialChanged)
        {
            Credential = credential;
        }

        Name = name;
        ProviderType = providerType;
        Settings = settings;
        UpdatedAt = DateTime.UtcNow;

        return credentialChanged;
    }
}
