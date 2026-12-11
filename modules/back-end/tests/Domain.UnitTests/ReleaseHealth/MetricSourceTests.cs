using Domain.ReleaseHealth;

namespace Domain.UnitTests.ReleaseHealth;

public class MetricSourceTests
{
    private const string Prometheus = MetricSourceProviderTypes.PrometheusCompatible;
    private const string AzureMonitor = MetricSourceProviderTypes.AzureMonitor;

    private static MetricSourceCredential Token(string token) =>
        token == null ? null : new() { Prometheus = new PrometheusCredential { Token = token } };

    [Theory]
    [InlineData(null, Prometheus, false, "token-1")] // keeps it
    [InlineData("token-2", Prometheus, true, "token-2")] // replaces it
    [InlineData(null, AzureMonitor, true, null)] // clears it on a provider change
    public void Update_KeepsReplacesOrClearsCredential(
        string newToken, string providerType, bool expectedChanged, string expectedToken)
    {
        var metricSource = new MetricSource(Guid.NewGuid(), "Prometheus", Prometheus, new MetricSourceSettings(), Token("token-1"));

        var credentialChanged = metricSource.Update("Renamed", providerType, new MetricSourceSettings(), Token(newToken));

        Assert.Equal(expectedChanged, credentialChanged);
        Assert.Equal(expectedToken, metricSource.Credential?.Prometheus.Token);
    }
}
