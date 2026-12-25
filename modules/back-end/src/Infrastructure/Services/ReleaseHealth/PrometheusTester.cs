using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Application.ReleaseHealth;
using Application.Services.ReleaseHealth;
using Domain.ReleaseHealth;
using Microsoft.Security.AntiSSRF;

namespace Infrastructure.Services.ReleaseHealth;

/// <summary>
/// Tests a connection with the constant query vector(1), which needs no collected metrics, and runs a binding's PromQL
/// with query_range.
/// </summary>
public class PrometheusTester : IConnectionTester
{
    // the last second of the year 9999, the latest time a DateTimeOffset can hold
    private const long MaxUnixSeconds = 253402300799;

    private readonly HttpClient _client;

    public PrometheusTester(HttpClient client)
    {
        _client = client;
        _client.Timeout = TimeSpan.FromSeconds(8);
        _client.MaxResponseContentBufferSize = 64 * 1024;
    }

    public string ProviderType => MetricSourceProviderTypes.PrometheusCompatible;

    /// <summary>
    /// The endpoint is entered by a user, so on SaaS the handler only connects to public addresses. Self-hosted
    /// deployments can use any address, because Prometheus often runs on a private network.
    /// Neither follows redirects. Cookies are off because the handler is shared: one left by an earlier test
    /// could sign in a later one.
    /// </summary>
    internal static HttpMessageHandler CreateHandler(bool isSaas)
    {
        if (isSaas)
        {
            var guarded = (AntiSSRFHandler)WebhookHandlerFactory.CreateHandler([], []);
            guarded.AllowAutoRedirect = false;
            guarded.UseCookies = false;
            return guarded;
        }

        var handler = WebhookHandlerFactory.CreateTrustedHandler();
        handler.UseCookies = false;
        return handler;
    }

    public async Task<ConnectionTestResult> TestAsync(
        MetricSourceSettings settings,
        MetricSourceCredential? credential,
        CancellationToken cancellationToken)
    {
        var form = new Dictionary<string, string>
        {
            ["query"] = "vector(1)",
            ["timeout"] = "5s"
        };

        var (content, failure) = await SendAsync(
            settings, credential, "query", form, x => ConnectionTestFailure.From(x).Reason, cancellationToken
        );
        if (failure != null)
        {
            return ConnectionTestResult.Failed(failure);
        }

        return IsExpected(content!)
            ? ConnectionTestResult.Ok()
            : ConnectionTestResult.Failed(ConnectionTestReasons.UnexpectedResponse);
    }

    public async Task<PreviewResult> PreviewAsync(
        MetricSourceSettings settings,
        MetricSourceCredential? credential,
        QueryConfiguration query,
        DateTime start,
        DateTime end,
        CancellationToken cancellationToken)
    {
        var form = new Dictionary<string, string>
        {
            ["query"] = query.Prometheus.Promql,
            ["start"] = new DateTimeOffset(start).ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture),
            ["end"] = new DateTimeOffset(end).ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture),
            ["step"] = query.Prometheus.Step,
            ["timeout"] = "5s"
        };

        var (content, failure) = await SendAsync(
            settings, credential, "query_range", form, ConnectionTestFailure.FromQuery, cancellationToken
        );

        return failure != null ? PreviewResult.Failed(failure) : ReadSeries(content!);
    }

    /// <summary>
    /// Sends a query to the Prometheus HTTP API.
    /// </summary>
    /// <returns>The content of a successful response, or the reason the request failed.</returns>
    private async Task<(byte[]? Content, string? Failure)> SendAsync(
        MetricSourceSettings settings,
        MetricSourceCredential? credential,
        string api,
        Dictionary<string, string> form,
        Func<HttpStatusCode, string> failureOf,
        CancellationToken cancellationToken)
    {
        var endpoint = new Uri(settings.Prometheus.Endpoint).AbsoluteUri.TrimEnd('/');
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{endpoint}/api/v1/{api}");
        request.Content = new FormUrlEncodedContent(form);

        var authentication = settings.Prometheus.Authentication;
        switch (authentication.Type)
        {
            case PrometheusAuthenticationTypes.BearerToken:
                var token = credential?.Prometheus?.Token;
                if (string.IsNullOrWhiteSpace(token))
                {
                    return (null, ConnectionTestReasons.CredentialMissing);
                }

                // a header can't carry other characters, such as a pasted line break
                if (token.Any(x => x is < ' ' or > '~'))
                {
                    return (null, ConnectionTestReasons.AuthenticationFailed);
                }

                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                break;

            case PrometheusAuthenticationTypes.Basic:
                var password = credential?.Prometheus?.Password;
                if (string.IsNullOrWhiteSpace(password))
                {
                    return (null, ConnectionTestReasons.CredentialMissing);
                }

                var userPassword = Encoding.UTF8.GetBytes($"{authentication.Username}:{password}");
                request.Headers.Authorization =
                    new AuthenticationHeaderValue("Basic", Convert.ToBase64String(userPassword));
                break;
        }

        try
        {
            using var response = await _client.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return (null, failureOf(response.StatusCode));
            }

            return (await response.Content.ReadAsByteArrayAsync(cancellationToken), null);
        }
        catch (AntiSSRFException)
        {
            return (null, ConnectionTestReasons.EndpointNotAllowed);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return (null, ConnectionTestReasons.Timeout);
        }
        catch (HttpRequestException ex)
        {
            return (null, ConnectionTestFailure.From(ex).Reason);
        }
    }

    // a 200 alone proves nothing: a login or error page can return one too
    private static bool IsExpected(byte[] content)
    {
        if (!TryRead<QueryResponse>(content, out var response))
        {
            return false;
        }

        return response is { Status: "success", Warnings: null, Data: { ResultType: "vector", Result: [var sample] } } &&
               sample?.Value is [_, { ValueKind: JsonValueKind.String } value] &&
               value.GetString() == "1";
    }

    /// <summary>
    /// Reads the points of a query_range response with at most one series.
    /// </summary>
    private static PreviewResult ReadSeries(byte[] content)
    {
        // warnings mean a partial result, e.g. from a store that didn't answer
        if (!TryRead<RangeResponse>(content, out var response) ||
            response is not { Status: "success", Warnings: null, Data: { ResultType: "matrix", Result: { } series } })
        {
            return PreviewResult.Failed(ConnectionTestReasons.UnexpectedResponse);
        }

        switch (series.Length)
        {
            case 0:
                return PreviewResult.Ok([]);
            case > 1:
                return PreviewResult.Failed(PreviewReasons.NotSingleSeries);
        }

        // a native histogram comes as "histograms" instead of "values"
        if (series[0] is not { Values: { } values, Histograms: null })
        {
            return PreviewResult.Failed(PreviewReasons.NonNumericValue);
        }

        var points = new List<MetricPoint>();
        foreach (var value in values)
        {
            if (value is not [{ ValueKind: JsonValueKind.Number } time, { ValueKind: JsonValueKind.String } number] ||
                !TryParseValue(number.GetString()!, out var parsed))
            {
                return PreviewResult.Failed(ConnectionTestReasons.UnexpectedResponse);
            }

            var seconds = time.GetDouble();
            if (seconds is < 0 or > MaxUnixSeconds)
            {
                return PreviewResult.Failed(ConnectionTestReasons.UnexpectedResponse);
            }

            var timestamp = DateTimeOffset.FromUnixTimeMilliseconds((long)(seconds * 1000)).UtcDateTime;
            points.Add(new MetricPoint(timestamp, parsed));
        }

        return PreviewResult.Ok(points);
    }

    // Prometheus writes the non-finite values as NaN, +Inf and -Inf
    private static bool TryParseValue(string text, out double value)
    {
        switch (text)
        {
            case "+Inf":
                value = double.PositiveInfinity;
                return true;
            case "-Inf":
                value = double.NegativeInfinity;
                return true;
            default:
                return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
        }
    }

    private static bool TryRead<T>(byte[] content, out T? response)
    {
        try
        {
            response = JsonSerializer.Deserialize<T>(content, JsonSerializerOptions.Web);
            return true;
        }
        catch (JsonException)
        {
            response = default;
            return false;
        }
    }

    private record QueryResponse(string? Status, QueryData? Data, JsonElement? Warnings);

    private record QueryData(string? ResultType, Sample?[]? Result);

    private record Sample(JsonElement[]? Value);

    private record RangeResponse(string? Status, RangeData? Data, JsonElement? Warnings);

    private record RangeData(string? ResultType, Series?[]? Result);

    private record Series(JsonElement[]?[]? Values, JsonElement? Histograms);
}
