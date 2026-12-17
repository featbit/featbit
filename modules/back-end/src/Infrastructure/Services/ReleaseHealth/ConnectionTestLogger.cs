using Microsoft.Extensions.Http.Logging;
using Microsoft.Extensions.Logging;

namespace Infrastructure.Services.ReleaseHealth;

/// <summary>
/// Logs the requests of the connection testers without their headers or bodies, which carry credentials.
/// It replaces the default HTTP client logging, whose trace logs pass the real header values to Serilog.
/// </summary>
public partial class ConnectionTestLogger(ILogger<ConnectionTestLogger> logger) : IHttpClientLogger
{
    public object? LogRequestStart(HttpRequestMessage request) => null;

    public void LogRequestStop(
        object? context,
        HttpRequestMessage request,
        HttpResponseMessage response,
        TimeSpan elapsed)
    {
        Log.RequestStopped(logger, request.Method.Method, GetUrl(request), (int)response.StatusCode, elapsed.TotalMilliseconds);
    }

    public void LogRequestFailed(
        object? context,
        HttpRequestMessage request,
        HttpResponseMessage? response,
        Exception exception,
        TimeSpan elapsed)
    {
        // the exception's type only: its message can quote what the provider returned
        Log.RequestFailed(logger, request.Method.Method, GetUrl(request), exception.GetType().Name, elapsed.TotalMilliseconds);
    }

    // without user info or a query string, which can hold credentials
    private static string GetUrl(HttpRequestMessage request) =>
        request.RequestUri is { IsAbsoluteUri: true } uri
            ? $"{uri.Scheme}://{uri.Authority}{uri.AbsolutePath}"
            : string.Empty;

    private static partial class Log
    {
        [LoggerMessage(1, LogLevel.Information, "{Method} {Url} responded {StatusCode} in {ElapsedMs:0}ms",
            EventName = "RequestStopped")]
        public static partial void RequestStopped(ILogger logger, string method, string url, int statusCode, double elapsedMs);

        [LoggerMessage(2, LogLevel.Information, "{Method} {Url} failed with {ExceptionType} after {ElapsedMs:0}ms",
            EventName = "RequestFailed")]
        public static partial void RequestFailed(ILogger logger, string method, string url, string exceptionType, double elapsedMs);
    }
}
