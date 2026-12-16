namespace Domain.ReleaseHealth;

public class AzureMonitorAuthenticationModes
{
    public const string ManagedIdentity = "managed-identity";

    public const string ClientSecret = "client-secret";

    public static readonly string[] All = { ManagedIdentity, ClientSecret };

    public static bool IsDefined(string mode)
    {
        return All.Contains(mode);
    }
}
