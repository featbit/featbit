namespace Domain.ReleaseHealth;

public class MetricSource : AuditedEntity
{
    public Guid EnvId { get; set; }
    public string Name { get; set; }
    public string ProviderType { get; set; }
    public MetricSourceSettings Settings { get; set; }

    /// <summary>
    /// The encrypted <see cref="MetricSourceCredential"/>: the provider's secrets, such as a password, bearer token
    /// or client secret. Null when there is none. Never returned by the API.
    /// </summary>
    public string Credential { get; set; }

    public MetricSource(
        Guid envId,
        string name,
        string providerType,
        MetricSourceSettings settings,
        string credential)
    {
        EnvId = envId;
        Name = name;
        ProviderType = providerType;
        Settings = settings;
        Credential = credential;
    }

    /// <summary>
    /// Updates the metric source with an encrypted credential. A null <paramref name="credential"/> keeps the stored credential,
    /// because the API never returns it for clients to send back. A credential belongs to one provider and, for
    /// Prometheus, to one endpoint, so it is cleared when either changes without a new one. Otherwise a changed
    /// endpoint would receive a credential that was entered for another server.
    /// </summary>
    /// <returns>Whether the credential was replaced or cleared; false when the stored one is kept.</returns>
    public bool Update(
        string name,
        string providerType,
        MetricSourceSettings settings,
        string credential)
    {
        var credentialChanged = credential != null ||
                                providerType != ProviderType ||
                                settings.Prometheus?.Endpoint != Settings.Prometheus?.Endpoint;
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
