namespace Domain.ReleaseHealth;

/// <summary>
/// The non-sensitive settings of an Azure Monitor metric source. Client secrets are not part of it.
/// </summary>
public class AzureMonitorSettings
{
    /// <summary>
    /// The Log Analytics workspace ID.
    /// </summary>
    public string WorkspaceId { get; set; }

    /// <summary>
    /// The non-sensitive authentication settings.
    /// </summary>
    public AzureMonitorAuthentication Authentication { get; set; }

    public bool IsValid()
    {
        return !string.IsNullOrWhiteSpace(WorkspaceId) && AzureMonitorAuthenticationModes.IsDefined(Authentication?.Mode);
    }
}

public class AzureMonitorAuthentication
{
    /// <summary>
    /// The authentication mode. Can be "managed-identity" or "client-secret".
    /// </summary>
    public string Mode { get; set; }

    /// <summary>
    /// The Microsoft Entra tenant ID.
    /// </summary>
    public string TenantId { get; set; }

    /// <summary>
    /// The Microsoft Entra application (client) ID.
    /// </summary>
    public string ClientId { get; set; }
}
