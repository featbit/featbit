using System.Text.Json;
using Application.Bases;
using Application.ReleaseMetricSourceConnections;
using Domain.ReleaseMetricSourceConnections;

namespace Application.UnitTests.Validators;

public class MetricSourceConnectionValidatorTests
{
    private static JsonElement Json(string json) => JsonDocument.Parse(json).RootElement;

    private static CreateMetricSourceConnection Prometheus(
        string providerConfig = """{"endpoint":"https://prometheus.example.com"}""",
        string authentication = """{"type":"basic","username":"reader"}""") => new(Guid.NewGuid(), new()
    {
        Name = "Production Prometheus",
        ProviderType = MetricSourceProviderTypes.PrometheusCompatible,
        ProviderConfig = Json(providerConfig),
        Authentication = Json(authentication)
    });

    [Fact]
    public void Prometheus_PublicSettings_IsValid()
    {
        var result = new CreateMetricSourceConnectionValidator().Validate(Prometheus());

        Assert.True(result.IsValid);
    }

    [Fact]
    public void AzureMonitor_PublicSettings_IsValid()
    {
        var request = new UpdateMetricSourceConnection(Guid.NewGuid(), Guid.NewGuid(), new MetricSourceConnectionPayload
        {
            Name = "Azure Monitor",
            ProviderType = MetricSourceProviderTypes.AzureMonitor,
            ProviderConfig = Json("""{"workspaceId":"ws-1"}"""),
            Authentication = Json("""{"mode":"client-secret","tenantId":"t-1","clientId":"c-1"}""")
        });

        var result = new UpdateMetricSourceConnectionValidator().Validate(request);

        Assert.True(result.IsValid);
    }

    [Fact]
    public void EmptyName_HasRequiredError()
    {
        var request = Prometheus();
        request.Name = "";

        var result = new CreateMetricSourceConnectionValidator().Validate(request);

        Assert.Contains(result.Errors, x => x.ErrorCode == ErrorCodes.Required("name"));
    }

    [Fact]
    public void UnknownProviderType_HasInvalidError()
    {
        var request = Prometheus();
        request.ProviderType = "datadog";

        var result = new CreateMetricSourceConnectionValidator().Validate(request);

        Assert.Contains(result.Errors, x => x.ErrorCode == ErrorCodes.Invalid("providerType"));
    }

    [Theory]
    [InlineData("""{"endpoint":"https://prometheus.example.com","password":"secret"}""")]
    [InlineData("""{"endpoint":"https://user:secret@prometheus.example.com"}""")]
    [InlineData("""{"endpoint":"https://prometheus.example.com?token=secret"}""")]
    public void Prometheus_ProviderConfigWithSecrets_HasInvalidError(string providerConfig)
    {
        var result = new CreateMetricSourceConnectionValidator().Validate(Prometheus(providerConfig));

        Assert.Contains(result.Errors, x => x.ErrorCode == ErrorCodes.Invalid("providerConfig"));
    }

    [Fact]
    public void Prometheus_AuthenticationWithPassword_HasInvalidError()
    {
        var request = Prometheus(authentication: """{"type":"basic","username":"reader","password":"secret"}""");

        var result = new CreateMetricSourceConnectionValidator().Validate(request);

        Assert.Contains(result.Errors, x => x.ErrorCode == ErrorCodes.Invalid("authentication"));
    }
}
