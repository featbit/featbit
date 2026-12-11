using Domain.ReleaseHealth;

namespace Domain.UnitTests.ReleaseHealth;

public class MetricSourceCredentialTests
{
    private static MetricSourceCredential PrometheusToken(string token = "token-1") => new()
    {
        Prometheus = new PrometheusCredential { Token = token }
    };

    [Fact]
    public void MatchingProviderCredential_IsValid()
    {
        Assert.True(PrometheusToken().IsValid(MetricSourceProviderTypes.PrometheusCompatible));

        var azureMonitor = new MetricSourceCredential { AzureMonitor = new AzureMonitorCredential { ClientSecret = "secret-1" } };
        Assert.True(azureMonitor.IsValid(MetricSourceProviderTypes.AzureMonitor));
    }

    [Fact]
    public void MissingMismatchedOrBlankCredential_IsInvalid()
    {
        Assert.False(new MetricSourceCredential().IsValid(MetricSourceProviderTypes.PrometheusCompatible));
        Assert.False(PrometheusToken().IsValid(MetricSourceProviderTypes.AzureMonitor));
        Assert.False(PrometheusToken(" ").IsValid(MetricSourceProviderTypes.PrometheusCompatible));
    }
}
