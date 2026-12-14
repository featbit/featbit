using Domain.ReleaseHealth;

namespace Domain.UnitTests.ReleaseHealth;

public class MetricSourceSettingsTests
{
    private const string Prometheus = MetricSourceProviderTypes.PrometheusCompatible;

    private static MetricSourceSettings PrometheusSettings(
        string endpoint = "https://prometheus.example.com", string type = PrometheusAuthenticationTypes.Basic) => new()
    {
        Prometheus = new PrometheusSettings { Endpoint = endpoint, Authentication = new PrometheusAuthentication { Type = type } }
    };

    private static MetricSourceSettings AzureMonitorSettings(string mode = AzureMonitorAuthenticationModes.ManagedIdentity) => new()
    {
        AzureMonitor = new AzureMonitorSettings { WorkspaceId = "ws-1", Authentication = new AzureMonitorAuthentication { Mode = mode } }
    };

    [Fact]
    public void MatchingProviderSettings_IsValid()
    {
        Assert.True(PrometheusSettings().IsValid(Prometheus));
        Assert.True(AzureMonitorSettings().IsValid(MetricSourceProviderTypes.AzureMonitor));
    }

    [Fact]
    public void InvalidSettings_IsInvalid()
    {
        var both = PrometheusSettings();
        both.AzureMonitor = AzureMonitorSettings().AzureMonitor;

        Assert.False(both.IsValid(Prometheus));
        Assert.False(new MetricSourceSettings().IsValid(Prometheus));
        Assert.False(PrometheusSettings().IsValid(MetricSourceProviderTypes.AzureMonitor));
        // the endpoint must be an absolute http(s) URL
        Assert.False(PrometheusSettings("prometheus.example.com").IsValid(Prometheus));
        Assert.False(PrometheusSettings("ftp://prometheus.example.com").IsValid(Prometheus));
        // credentials must not be stored in the endpoint
        Assert.False(PrometheusSettings("https://user:secret@prometheus.example.com").IsValid(Prometheus));
        Assert.False(PrometheusSettings("https://prometheus.example.com?token=secret").IsValid(Prometheus));
        Assert.False(PrometheusSettings("https://prometheus.example.com#token=secret").IsValid(Prometheus));
        // unknown authentication type or mode
        Assert.False(PrometheusSettings(type: "oauth2").IsValid(Prometheus));
        Assert.False(AzureMonitorSettings("workload-identity").IsValid(MetricSourceProviderTypes.AzureMonitor));
    }
}
