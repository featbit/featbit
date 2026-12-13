using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Application.ReleaseHealth;
using Application.Services.ReleaseHealth;
using Domain.ReleaseHealth;
using Microsoft.Security.AntiSSRF;

namespace Infrastructure.Services.ReleaseHealth;

/// <summary>
/// Runs the constant query vector(1), which needs no collected metrics.
/// </summary>
public class PrometheusTester : IConnectionTester
{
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
        var endpoint = new Uri(settings.Prometheus.Endpoint).AbsoluteUri.TrimEnd('/');
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{endpoint}/api/v1/query");
        request.Content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["query"] = "vector(1)",
            ["timeout"] = "5s"
        });

        var authentication = settings.Prometheus.Authentication;
        switch (authentication.Type)
        {
            case PrometheusAuthenticationTypes.BearerToken:
                var token = credential?.Prometheus?.Token;
                if (string.IsNullOrWhiteSpace(token))
                {
                    return ConnectionTestResult.Failed(ConnectionTestReasons.CredentialMissing);
                }

                // a header can't carry other characters, such as a pasted line break
                if (token.Any(x => x is < ' ' or > '~'))
                {
                    return ConnectionTestResult.Failed(ConnectionTestReasons.AuthenticationFailed);
                }

                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                break;

            case PrometheusAuthenticationTypes.Basic:
                var password = credential?.Prometheus?.Password;
                if (string.IsNullOrWhiteSpace(password))
                {
                    return ConnectionTestResult.Failed(ConnectionTestReasons.CredentialMissing);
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
                return ConnectionTestFailure.From(response.StatusCode);
            }

            var content = await response.Content.ReadAsByteArrayAsync(cancellationToken);
            return IsExpected(content)
                ? ConnectionTestResult.Ok()
                : ConnectionTestResult.Failed(ConnectionTestReasons.UnexpectedResponse);
        }
        catch (AntiSSRFException)
        {
            return ConnectionTestResult.Failed(ConnectionTestReasons.EndpointNotAllowed);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return ConnectionTestResult.Failed(ConnectionTestReasons.Timeout);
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

    // a 200 alone proves nothing: a login or error page can return one too
    private static bool IsExpected(byte[] content)
    {
        var response = JsonSerializer.Deserialize<QueryResponse>(content, JsonSerializerOptions.Web);

        return response is { Status: "success", Warnings: null, Data: { ResultType: "vector", Result: [var sample] } } &&
               sample?.Value is [_, { ValueKind: JsonValueKind.String } value] &&
               value.GetString() == "1";
    }

    private record QueryResponse(string? Status, QueryData? Data, JsonElement? Warnings);

    private record QueryData(string? ResultType, Sample?[]? Result);

    private record Sample(JsonElement[]? Value);
}
