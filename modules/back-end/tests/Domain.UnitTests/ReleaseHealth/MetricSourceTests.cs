using Domain.ReleaseHealth;

namespace Domain.UnitTests.ReleaseHealth;

public class MetricSourceTests
{
    private const string Prometheus = MetricSourceProviderTypes.PrometheusCompatible;
    private const string AzureMonitor = MetricSourceProviderTypes.AzureMonitor;

    [Theory]
    [InlineData(null, Prometheus, false, "encrypted-1")] // keeps it
    [InlineData("encrypted-2", Prometheus, true, "encrypted-2")] // replaces it
    [InlineData(null, AzureMonitor, true, null)] // clears it on a provider change
    public void Update_KeepsReplacesOrClearsCredential(
        string newCredential, string providerType, bool expectedChanged, string expectedCredential)
    {
        var metricSource = new MetricSource(Guid.NewGuid(), "Prometheus", Prometheus, new MetricSourceSettings(), "encrypted-1");

        var credentialChanged = metricSource.Update("Renamed", providerType, new MetricSourceSettings(), newCredential);

        Assert.Equal(expectedChanged, credentialChanged);
        Assert.Equal(expectedCredential, metricSource.Credential);
    }
}
