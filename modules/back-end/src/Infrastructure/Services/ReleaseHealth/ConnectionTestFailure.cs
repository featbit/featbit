using System.Net;
using Application.ReleaseHealth;

namespace Infrastructure.Services.ReleaseHealth;

/// <summary>
/// Maps a failed provider request to a safe reason.
/// </summary>
internal static class ConnectionTestFailure
{
    public static ConnectionTestResult From(HttpStatusCode statusCode) => ConnectionTestResult.Failed(
        statusCode switch
        {
            HttpStatusCode.Unauthorized => ConnectionTestReasons.AuthenticationFailed,
            HttpStatusCode.Forbidden => ConnectionTestReasons.AccessDenied,
            _ => ConnectionTestReasons.UnexpectedResponse
        }
    );

    public static ConnectionTestResult From(HttpRequestException exception) => ConnectionTestResult.Failed(
        exception.HttpRequestError switch
        {
            // the server answered, but not with HTTP, or with more than the size limit
            HttpRequestError.InvalidResponse or HttpRequestError.ConfigurationLimitExceeded =>
                ConnectionTestReasons.UnexpectedResponse,
            _ => ConnectionTestReasons.Unreachable
        }
    );
}
