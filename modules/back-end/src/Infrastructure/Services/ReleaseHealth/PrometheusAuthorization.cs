using System.Net.Http.Headers;
using System.Text;
using Application.ReleaseHealth;
using Domain.ReleaseHealth;

namespace Infrastructure.Services.ReleaseHealth;

internal static class PrometheusAuthorization
{
    /// <summary>
    /// Adds the Authorization header that the metric source's authentication type needs, if any.
    /// </summary>
    /// <returns>Null when the request is ready, otherwise one of <see cref="ConnectionTestReasons"/>.</returns>
    public static string? Apply(
        HttpRequestMessage request,
        PrometheusSettings settings,
        MetricSourceCredential? credential)
    {
        var authentication = settings.Authentication;
        switch (authentication.Type)
        {
            case PrometheusAuthenticationTypes.BearerToken:
                var token = credential?.Prometheus?.Token;
                if (string.IsNullOrWhiteSpace(token))
                {
                    return ConnectionTestReasons.CredentialMissing;
                }

                // a header can't carry other characters, such as a pasted line break
                if (token.Any(x => x is < ' ' or > '~'))
                {
                    return ConnectionTestReasons.AuthenticationFailed;
                }

                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                break;

            case PrometheusAuthenticationTypes.Basic:
                var password = credential?.Prometheus?.Password;
                if (string.IsNullOrWhiteSpace(password))
                {
                    return ConnectionTestReasons.CredentialMissing;
                }

                var userPassword = Encoding.UTF8.GetBytes($"{authentication.Username}:{password}");
                request.Headers.Authorization =
                    new AuthenticationHeaderValue("Basic", Convert.ToBase64String(userPassword));
                break;
        }

        return null;
    }
}
