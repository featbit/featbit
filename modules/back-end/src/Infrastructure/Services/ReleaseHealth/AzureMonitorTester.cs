using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Xml;
using Application.ReleaseHealth;
using Application.Services.ReleaseHealth;
using Azure.Core;
using Azure.Core.Pipeline;
using Azure.Identity;
using Domain.ReleaseHealth;

namespace Infrastructure.Services.ReleaseHealth;

/// <summary>
/// Gets a Microsoft Entra token and runs a Log Analytics query: the constant print 1, which reads no table, to test a
/// connection, or a binding's KQL to preview it.
/// </summary>
public class AzureMonitorTester : IConnectionTester
{
    private const string Scope = "https://api.loganalytics.io/.default";

    // for getting the token and running the query together
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    private static readonly string[] NumericTypes = ["int", "long", "real", "decimal"];

    private readonly HttpClient _client;

    public AzureMonitorTester(HttpClient client)
    {
        _client = client;
        _client.MaxResponseContentBufferSize = 64 * 1024;
    }

    public string ProviderType => MetricSourceProviderTypes.AzureMonitor;

    public async Task<ConnectionTestResult> TestAsync(
        MetricSourceSettings settings,
        MetricSourceCredential? credential,
        CancellationToken cancellationToken)
    {
        var (content, failure) = await SendAsync(
            settings, credential, new { query = "print 1" }, x => ConnectionTestFailure.From(x).Reason, cancellationToken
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
        CancellationToken cancellationToken)
    {
        // the timespan limits the query to the last hour, on top of any time filter in the KQL
        var body = new { query = query.AzureMonitor.Kql, timespan = XmlConvert.ToString(PreviewResult.Range) };

        var (content, failure) = await SendAsync(
            settings, credential, body, ConnectionTestFailure.FromQuery, cancellationToken
        );

        return failure != null ? PreviewResult.Failed(failure) : ReadSeries(content!);
    }

    /// <summary>
    /// Gets a token and sends a query to the Log Analytics API.
    /// </summary>
    /// <returns>The content of a successful response, or the reason the request failed.</returns>
    private async Task<(byte[]? Content, string? Failure)> SendAsync(
        MetricSourceSettings settings,
        MetricSourceCredential? credential,
        object body,
        Func<HttpStatusCode, string> failureOf,
        CancellationToken cancellationToken)
    {
        var authentication = settings.AzureMonitor.Authentication;
        if (authentication.Mode != AzureMonitorAuthenticationModes.ClientSecret)
        {
            return (null, ConnectionTestReasons.AuthenticationModeNotSupported);
        }

        var clientSecret = credential?.AzureMonitor?.ClientSecret;
        if (string.IsNullOrWhiteSpace(clientSecret))
        {
            return (null, ConnectionTestReasons.CredentialMissing);
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(Timeout);

        try
        {
            var token = await GetTokenAsync(authentication, clientSecret, timeout.Token);

            var workspaceId = Uri.EscapeDataString(settings.AzureMonitor.WorkspaceId.Trim());
            using var request = new HttpRequestMessage(
                HttpMethod.Post,
                $"https://api.loganalytics.azure.com/v1/workspaces/{workspaceId}/query"
            );
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            request.Content = JsonContent.Create(body);

            using var response = await _client.SendAsync(request, timeout.Token);
            if (!response.IsSuccessStatusCode)
            {
                return (null, failureOf(response.StatusCode));
            }

            return (await response.Content.ReadAsByteArrayAsync(timeout.Token), null);
        }
        catch (Exception) when (timeout.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            return (null, ConnectionTestReasons.Timeout);
        }
        catch (AuthenticationFailedException ex)
        {
            // also thrown when the sign-in address can't be reached
            return (null, IsUnreachable(ex) ? ConnectionTestReasons.Unreachable : ConnectionTestReasons.AuthenticationFailed);
        }
        catch (ArgumentException)
        {
            // the tenant id or client id is missing or malformed
            return (null, ConnectionTestReasons.AuthenticationFailed);
        }
        catch (HttpRequestException ex)
        {
            return (null, ConnectionTestFailure.From(ex).Reason);
        }
    }

    private async Task<string> GetTokenAsync(
        AzureMonitorAuthentication authentication,
        string clientSecret,
        CancellationToken cancellationToken)
    {
        var options = new ClientSecretCredentialOptions
        {
            // set here because the default can be changed with AZURE_AUTHORITY_HOST
            AuthorityHost = AzureAuthorityHosts.AzurePublicCloud,
            Transport = new HttpClientTransport(_client)
        };
        options.Retry.MaxRetries = 0;

        // a new instance has no cached token, so every test checks the stored secret
        var credential = new ClientSecretCredential(
            authentication.TenantId,
            authentication.ClientId,
            clientSecret,
            options
        );

        var token = await credential.GetTokenAsync(new TokenRequestContext([Scope]), cancellationToken);
        return token.Token;
    }

    private static bool IsUnreachable(Exception? exception)
    {
        for (; exception != null; exception = exception.InnerException)
        {
            if (exception is HttpRequestException)
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsExpected(byte[] content)
    {
        // a 200 with an error is a partial result
        return TryRead(content, out var response) &&
               response is { Error: null, Tables: [{ Rows: [[{ ValueKind: JsonValueKind.Number } value]] }] } &&
               value.TryGetInt64(out var number) &&
               number == 1;
    }

    /// <summary>
    /// Reads the points of the primary table, which must have one datetime column and one numeric column.
    /// </summary>
    private static PreviewResult ReadSeries(byte[] content)
    {
        if (!TryRead(content, out var response) ||
            response is not { Error: null, Tables: [{ Columns: { } columns, Rows: { } rows }, ..] })
        {
            return PreviewResult.Failed(ConnectionTestReasons.UnexpectedResponse);
        }

        if (rows.Length == 0)
        {
            return PreviewResult.Ok([]);
        }

        // another column, such as a name in "by bin(TimeGenerated, 5m), Name", makes more than one series
        var timeColumn = Array.FindIndex(columns, x => x?.Type == "datetime");
        if (columns.Length != 2 || timeColumn < 0)
        {
            return PreviewResult.Failed(PreviewReasons.NotSingleSeries);
        }

        var valueColumn = 1 - timeColumn;
        if (!NumericTypes.Contains(columns[valueColumn]?.Type))
        {
            return PreviewResult.Failed(PreviewReasons.NonNumericValue);
        }

        var points = new List<MetricPoint>();
        foreach (var row in rows)
        {
            if (row is not { Length: 2 } ||
                row[timeColumn].ValueKind != JsonValueKind.String ||
                !row[timeColumn].TryGetDateTimeOffset(out var time))
            {
                return PreviewResult.Failed(PreviewReasons.NotSingleSeries);
            }

            if (!TryReadValue(row[valueColumn], out var value))
            {
                return PreviewResult.Failed(PreviewReasons.NonNumericValue);
            }

            points.Add(new MetricPoint(time.UtcDateTime, value));
        }

        // the rows of a series have one point per time, in any order
        if (points.DistinctBy(x => x.Timestamp).Count() != points.Count)
        {
            return PreviewResult.Failed(PreviewReasons.NotSingleSeries);
        }

        return PreviewResult.Ok(points.OrderBy(x => x.Timestamp).ToList());
    }

    // decimal values and the non-finite real values come as strings
    private static bool TryReadValue(JsonElement element, out double value)
    {
        value = 0;
        return element.ValueKind switch
        {
            JsonValueKind.Number => element.TryGetDouble(out value),
            JsonValueKind.String => double.TryParse(
                element.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out value
            ),
            _ => false
        };
    }

    private static bool TryRead(byte[] content, out QueryResponse? response)
    {
        try
        {
            response = JsonSerializer.Deserialize<QueryResponse>(content, JsonSerializerOptions.Web);
            return true;
        }
        catch (JsonException)
        {
            response = null;
            return false;
        }
    }

    private record QueryResponse(Table?[]? Tables, JsonElement? Error);

    private record Table(Column?[]? Columns, JsonElement[]?[]? Rows);

    private record Column(string? Type);
}
