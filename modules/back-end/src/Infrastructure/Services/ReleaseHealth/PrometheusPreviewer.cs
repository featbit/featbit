using System.Globalization;
using System.Net;
using System.Text.Json;
using Application.ReleaseHealth;
using Application.Services.ReleaseHealth;
using Domain.ReleaseHealth;
using Microsoft.Security.AntiSSRF;

namespace Infrastructure.Services.ReleaseHealth;

/// <summary>
/// Runs a binding's PromQL as a read-only query_range over the last hour. It uses the same HTTP handler as
/// <see cref="PrometheusTester"/>, so the same address rules apply.
/// </summary>
public class PrometheusPreviewer : IQueryPreviewer
{
    // the longest provider message passed on, for a query Prometheus can't parse
    private const int MaxErrorLength = 500;

    private static readonly TimeSpan Range = TimeSpan.FromHours(1);

    private readonly HttpClient _client;

    public PrometheusPreviewer(HttpClient client)
    {
        _client = client;
        _client.Timeout = TimeSpan.FromSeconds(8);

        // an hour of one series at the smallest step is about 4 KB; more than this is many series
        _client.MaxResponseContentBufferSize = 1024 * 1024;
    }

    public string ProviderType => MetricSourceProviderTypes.PrometheusCompatible;

    public async Task<QueryPreview> PreviewAsync(
        MetricSourceSettings settings,
        MetricSourceCredential? credential,
        SourceQuery query,
        CancellationToken cancellationToken)
    {
        var step = PrometheusQuery.Steps[query.Prometheus.Step];

        // whole steps, so that previews a few seconds apart return the same points
        var end = DateTimeOffset.FromUnixTimeSeconds(
            DateTimeOffset.UtcNow.ToUnixTimeSeconds() / (long)step.TotalSeconds * (long)step.TotalSeconds
        );
        var start = end - Range;

        var preview = new QueryPreview
        {
            Start = start.UtcDateTime,
            End = end.UtcDateTime,
            Step = query.Prometheus.Step
        };

        var endpoint = new Uri(settings.Prometheus.Endpoint).AbsoluteUri.TrimEnd('/');
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{endpoint}/api/v1/query_range");
        request.Content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["query"] = query.Prometheus.Promql,
            ["start"] = start.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture),
            ["end"] = end.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture),
            ["step"] = step.TotalSeconds.ToString(CultureInfo.InvariantCulture),
            ["timeout"] = "5s"
        });

        var notReady = PrometheusAuthorization.Apply(request, settings.Prometheus, credential);
        if (notReady != null)
        {
            return preview.Fail(notReady);
        }

        try
        {
            using var response = await _client.SendAsync(request, cancellationToken);
            var content = await response.Content.ReadAsByteArrayAsync(cancellationToken);

            return response.IsSuccessStatusCode
                ? ReadPoints(preview, content)
                : ReadError(preview, response.StatusCode, content);
        }
        catch (AntiSSRFException)
        {
            return preview.Fail(QueryPreviewReasons.EndpointNotAllowed);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return preview.Fail(QueryPreviewReasons.Timeout);
        }
        catch (HttpRequestException ex)
        {
            return preview.Fail(ConnectionTestFailure.From(ex).Reason);
        }
        catch (JsonException)
        {
            return preview.Fail(QueryPreviewReasons.UnexpectedResponse);
        }
    }

    /// <summary>
    /// Checks the response has at most one series, of finite numbers in time order, and reads its points.
    /// </summary>
    internal static QueryPreview ReadPoints(QueryPreview preview, byte[] content)
    {
        var response = JsonSerializer.Deserialize<RangeResponse>(content, JsonSerializerOptions.Web);
        if (response is not { Status: "success", Data: { ResultType: "matrix", Result: { } series } })
        {
            return preview.Fail(QueryPreviewReasons.UnexpectedResponse);
        }

        preview.SeriesCount = series.Length;
        if (series.Length > 1)
        {
            return preview.Fail(QueryPreviewReasons.MultipleSeries);
        }

        // no data yet is allowed, and isn't read as zero
        if (series.Length == 0)
        {
            preview.Success = true;
            return preview;
        }

        // a native histogram sample comes as "histograms" instead of "values"
        if (series[0]?.Values is not { } values || series[0]!.Histograms != null)
        {
            return preview.Fail(QueryPreviewReasons.InvalidPoint);
        }

        double? lastTime = null;
        foreach (var value in values)
        {
            if (value is not [{ ValueKind: JsonValueKind.Number } time, { ValueKind: JsonValueKind.String } number] ||
                !double.TryParse(number.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed) ||
                !double.IsFinite(parsed) ||
                time.GetDouble() is var seconds && (seconds <= 0 || seconds <= lastTime))
            {
                preview.Points.Clear();
                return preview.Fail(QueryPreviewReasons.InvalidPoint);
            }

            lastTime = seconds;
            preview.Points.Add(new MetricPoint(
                DateTimeOffset.FromUnixTimeMilliseconds((long)(seconds * 1000)).UtcDateTime,
                parsed
            ));
        }

        preview.Success = true;
        return preview;
    }

    /// <summary>
    /// Maps a failed query to a safe reason. Only a parse error passes on Prometheus's message, which describes the
    /// user's own query.
    /// </summary>
    internal static QueryPreview ReadError(QueryPreview preview, HttpStatusCode statusCode, byte[] content)
    {
        switch (statusCode)
        {
            case HttpStatusCode.Unauthorized:
                return preview.Fail(QueryPreviewReasons.AuthenticationFailed);
            case HttpStatusCode.Forbidden:
                return preview.Fail(QueryPreviewReasons.AccessDenied);
        }

        ErrorResponse? error = null;
        try
        {
            error = JsonSerializer.Deserialize<ErrorResponse>(content, JsonSerializerOptions.Web);
        }
        catch (JsonException)
        {
            // an error page, not the Prometheus API
        }

        return error switch
        {
            { Status: "error", ErrorType: "bad_data", Error: { } message } when statusCode == HttpStatusCode.BadRequest =>
                preview.Fail(QueryPreviewReasons.QueryInvalid, Truncate(message)),
            { Status: "error", ErrorType: "timeout" or "canceled" } =>
                preview.Fail(QueryPreviewReasons.Timeout),
            { Status: "error", ErrorType: "execution" } =>
                preview.Fail(QueryPreviewReasons.QueryFailed),
            _ => preview.Fail(QueryPreviewReasons.UnexpectedResponse)
        };
    }

    private static string Truncate(string message) =>
        message.Length <= MaxErrorLength ? message : message[..MaxErrorLength];

    private record RangeResponse(string? Status, RangeData? Data);

    private record RangeData(string? ResultType, Series?[]? Result);

    private record Series(JsonElement[][]? Values, JsonElement? Histograms);

    private record ErrorResponse(string? Status, string? ErrorType, string? Error);
}
