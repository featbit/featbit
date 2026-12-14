namespace Domain.ReleaseHealth;

/// <summary>
/// The non-sensitive settings of a Prometheus-compatible metric source. Tokens and passwords are not part of it.
/// </summary>
public class PrometheusSettings
{
    /// <summary>
    /// The Prometheus HTTP API endpoint, e.g. https://prometheus.example.com.
    /// </summary>
    public string Endpoint { get; set; }

    /// <summary>
    /// The non-sensitive authentication settings.
    /// </summary>
    public PrometheusAuthentication Authentication { get; set; }

    public bool IsValid()
    {
        return IsValidEndpoint(Endpoint) && PrometheusAuthenticationTypes.IsDefined(Authentication?.Type);
    }

    private static bool IsValidEndpoint(string endpoint)
    {
        if (!Uri.TryCreate(endpoint, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) ||
            uri.Host.Length == 0)
        {
            return false;
        }

        // User info, query strings and fragments can expose credentials in API responses.
        return uri.UserInfo.Length == 0 && !endpoint.Contains('?') && !endpoint.Contains('#');
    }
}

public class PrometheusAuthentication
{
    /// <summary>
    /// The authentication type. Can be "none", "bearer_token" or "basic".
    /// </summary>
    public string Type { get; set; }

    /// <summary>
    /// The username for basic authentication.
    /// </summary>
    public string Username { get; set; }
}
