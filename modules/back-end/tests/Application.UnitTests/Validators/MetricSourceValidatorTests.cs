using Application.Bases;
using Application.ReleaseHealth;
using Domain.ReleaseHealth;

namespace Application.UnitTests.Validators;

public class MetricSourceValidatorTests
{
    private static readonly Guid WorkspaceId = Guid.NewGuid();
    private static readonly Guid OrgId = Guid.NewGuid();

    private static MetricSourcePayload Payload() => new()
    {
        Name = "Production Prometheus",
        ProviderType = MetricSourceProviderTypes.PrometheusCompatible,
        Settings = new MetricSourceSettings
        {
            Prometheus = new PrometheusSettings
            {
                Endpoint = "https://prometheus.example.com",
                Authentication = new PrometheusAuthentication { Type = PrometheusAuthenticationTypes.None }
            }
        }
    };

    [Fact]
    public void Create_ValidPayload_IsValid()
    {
        var request = new CreateMetricSource(WorkspaceId, OrgId, Guid.NewGuid(), Payload());

        var result = new CreateMetricSourceValidator().Validate(request);

        Assert.True(result.IsValid);
    }

    [Fact]
    public void Update_ValidPayload_IsValid()
    {
        var request = new UpdateMetricSource(WorkspaceId, OrgId, Guid.NewGuid(), Guid.NewGuid(), Payload());

        var result = new UpdateMetricSourceValidator().Validate(request);

        Assert.True(result.IsValid);
    }

    [Fact]
    public void EmptyName_HasRequiredError()
    {
        var request = new CreateMetricSource(WorkspaceId, OrgId, Guid.NewGuid(), Payload());
        request.Name = "";

        var result = new CreateMetricSourceValidator().Validate(request);

        Assert.Contains(result.Errors, x => x.ErrorCode == ErrorCodes.Required("name"));
    }

    [Fact]
    public void UnknownProviderType_HasInvalidError()
    {
        var request = new CreateMetricSource(WorkspaceId, OrgId, Guid.NewGuid(), Payload());
        request.ProviderType = "datadog";

        var result = new CreateMetricSourceValidator().Validate(request);

        Assert.Contains(result.Errors, x => x.ErrorCode == ErrorCodes.Invalid("providerType"));
    }

    [Fact]
    public void MissingSettings_HasRequiredError()
    {
        var request = new CreateMetricSource(WorkspaceId, OrgId, Guid.NewGuid(), Payload());
        request.Settings = null;

        var result = new CreateMetricSourceValidator().Validate(request);

        Assert.Contains(result.Errors, x => x.ErrorCode == ErrorCodes.Required("settings"));
    }

    [Fact]
    public void SettingsAndCredentialOfAnotherProvider_HaveInvalidErrors()
    {
        var request = new CreateMetricSource(WorkspaceId, OrgId, Guid.NewGuid(), Payload());
        request.ProviderType = MetricSourceProviderTypes.AzureMonitor;
        request.Credential = new MetricSourceCredential { Prometheus = new PrometheusCredential { Token = "token-1" } };

        var result = new CreateMetricSourceValidator().Validate(request);

        Assert.Contains(result.Errors, x => x.ErrorCode == ErrorCodes.Invalid("settings"));
        Assert.Contains(result.Errors, x => x.ErrorCode == ErrorCodes.Invalid("credential"));
    }
}
