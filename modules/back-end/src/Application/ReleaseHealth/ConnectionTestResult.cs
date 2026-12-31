namespace Application.ReleaseHealth;

public class ConnectionTestResult
{
    public bool Success { get; set; }

    /// <summary>
    /// Why the test failed: "CredentialMissing", "AuthenticationModeNotSupported", "EndpointNotAllowed",
    /// "AuthenticationFailed", "AccessDenied", "Timeout", "Unreachable" or "UnexpectedResponse". Null when it
    /// succeeded.
    /// </summary>
    public string Reason { get; set; }

    public static ConnectionTestResult Ok() => new() { Success = true };

    public static ConnectionTestResult Failed(string reason) => new() { Success = false, Reason = reason };
}

/// <summary>
/// The only details a failed connection test returns. Provider errors are never passed on, because they can
/// contain credentials or internal addresses.
/// </summary>
public static class ConnectionTestReasons
{
    public const string CredentialMissing = nameof(CredentialMissing);

    public const string AuthenticationModeNotSupported = nameof(AuthenticationModeNotSupported);

    public const string EndpointNotAllowed = nameof(EndpointNotAllowed);

    public const string AuthenticationFailed = nameof(AuthenticationFailed);

    public const string AccessDenied = nameof(AccessDenied);

    public const string Timeout = nameof(Timeout);

    public const string Unreachable = nameof(Unreachable);

    public const string UnexpectedResponse = nameof(UnexpectedResponse);
}
