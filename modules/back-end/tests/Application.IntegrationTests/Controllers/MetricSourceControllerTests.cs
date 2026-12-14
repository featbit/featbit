using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Application.Services.ReleaseHealth;
using Domain.ReleaseHealth;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moq;

namespace Application.IntegrationTests.Controllers;

[Collection(nameof(TestApp))]
[Trait("Category", "Host")]
public class MetricSourceControllerTests
{
    private static readonly string BasePath = $"/api/v1/envs/{TestWorkspace.Id}/release-health/metric-sources";
    private readonly TestApp _app;

    public MetricSourceControllerTests(TestApp app)
    {
        _app = app;
    }

    [Fact]
    public async Task Create_StoresMetricSourceInRouteEnvironment_AndSecretOnlyInCredential()
    {
        var service = new Mock<IMetricSourceService>();
        using var factory = CreateFactory(service.Object);
        using var client = await _app.CreateAuthenticatedClientAsync(factory, includeTenantContext: true);

        var response = await client.PostAsJsonAsync(BasePath, new
        {
            name = "Production Prometheus",
            providerType = MetricSourceProviderTypes.PrometheusCompatible,
            // a password is not a settings field, so it is dropped there
            settings = new
            {
                prometheus = new
                {
                    endpoint = "https://prometheus.example.com",
                    authentication = new { type = PrometheusAuthenticationTypes.Basic, password = "S3cr3t-Value" }
                }
            },
            credential = new { prometheus = new { password = "S3cr3t-Value" } }
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        service.Verify(x => x.AddOneAsync(It.Is<MetricSource>(c =>
            c.EnvId == TestWorkspace.Id &&
            c.Name == "Production Prometheus" &&
            c.Settings.Prometheus.Endpoint == "https://prometheus.example.com" &&
            !JsonSerializer.Serialize(c.Settings, JsonSerializerOptions.Web).Contains("S3cr3t-Value") &&
            c.Credential.Prometheus.Password == "S3cr3t-Value")), Times.Once);
        Assert.DoesNotContain("S3cr3t-Value", await response.Content.ReadAsStringAsync());
    }

    private Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> CreateFactory(
        IMetricSourceService service) =>
        _app.WithServices(services => services.Replace(ServiceDescriptor.Scoped(_ => service)));
}
