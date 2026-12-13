using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Application.ReleaseHealth;
using Application.Services.ReleaseHealth;
using Azure.Core;
using Azure.Core.Pipeline;
using Azure.Identity;
using Domain.ReleaseHealth;

namespace Infrastructure.Services.ReleaseHealth;

/// <summary>
/// Gets a Microsoft Entra token and runs the constant query print 1, which reads no table.
/// </summary>
public class AzureMonitorTester : IConnectionTester
{
    private const string Scope = "https://api.loganalytics.io/.default";

    // for getting the token and running the query together
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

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
        var authentication = settings.AzureMonitor.Authentication;
        if (authentication.Mode != AzureMonitorAuthenticationModes.ClientSecret)
        {
            return ConnectionTestResult.Failed(ConnectionTestReasons.AuthenticationModeNotSupported);
        }

        var clientSecret = credential?.AzureMonitor?.ClientSecret;
        if (string.IsNullOrWhiteSpace(clientSecret))
        {
            return ConnectionTestResult.Failed(ConnectionTestReasons.CredentialMissing);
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
            request.Content = JsonContent.Create(new { query = "print 1" });

            using var response = await _client.SendAsync(request, timeout.Token);
            if (!response.IsSuccessStatusCode)
            {
                return ConnectionTestFailure.From(response.StatusCode);
            }

            var content = await response.Content.ReadAsByteArrayAsync(timeout.Token);
            return IsExpected(content)
                ? ConnectionTestResult.Ok()
                : ConnectionTestResult.Failed(ConnectionTestReasons.UnexpectedResponse);
        }
        catch (Exception) when (timeout.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            return ConnectionTestResult.Failed(ConnectionTestReasons.Timeout);
        }
        catch (AuthenticationFailedException ex)
        {
            // also thrown when the sign-in address can't be reached
            return ConnectionTestResult.Failed(
                IsUnreachable(ex) ? ConnectionTestReasons.Unreachable : ConnectionTestReasons.AuthenticationFailed
            );
        }
        catch (ArgumentException)
        {
            // the tenant id or client id is missing or malformed
            return ConnectionTestResult.Failed(ConnectionTestReasons.AuthenticationFailed);
        }
        catch (HttpRequestException ex)
        {
            return ConnectionTestFailure.From(ex);
        }
        catch (JsonException)
        {
            return ConnectionTestResult.Failed(ConnectionTestReasons.UnexpectedResponse);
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
        var response = JsonSerializer.Deserialize<QueryResponse>(content, JsonSerializerOptions.Web);

        // a 200 with an error is a partial result
        return response is { Error: null, Tables: [{ Rows: [[{ ValueKind: JsonValueKind.Number } value]] }] } &&
               value.TryGetInt64(out var number) &&
               number == 1;
    }

    private record QueryResponse(Table?[]? Tables, JsonElement? Error);

    private record Table(JsonElement[]?[]? Rows);
}
