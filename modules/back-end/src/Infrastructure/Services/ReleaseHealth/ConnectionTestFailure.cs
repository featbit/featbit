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

    /// <summary>
    /// Maps a failed preview of a user's query. Providers answer 400 for a query they can't parse, and Prometheus 422
    /// for one it can't run.
    /// </summary>
    public static string FromQuery(HttpStatusCode statusCode) =>
        statusCode is HttpStatusCode.BadRequest or HttpStatusCode.UnprocessableEntity
            ? PreviewReasons.QueryInvalid
            : From(statusCode).Reason;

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
