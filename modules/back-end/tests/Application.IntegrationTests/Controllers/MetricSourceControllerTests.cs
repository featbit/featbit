using System.Net;
using System.Net.Http.Json;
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
    public async Task Create_StoresMetricSourceInRouteEnvironment()
    {
        var service = new Mock<IMetricSourceService>();
        using var factory = CreateFactory(service.Object);
        using var client = await _app.CreateAuthenticatedClientAsync(factory, includeTenantContext: true);

        var response = await client.PostAsJsonAsync(BasePath, new
        {
            name = "Production Prometheus",
            providerType = MetricSourceProviderTypes.PrometheusCompatible
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        service.Verify(x => x.AddOneAsync(It.Is<MetricSource>(c =>
            c.EnvId == TestWorkspace.Id &&
            c.Name == "Production Prometheus" &&
            c.ProviderType == MetricSourceProviderTypes.PrometheusCompatible)), Times.Once);
    }

    private Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> CreateFactory(
        IMetricSourceService service) =>
        _app.WithServices(services => services.Replace(ServiceDescriptor.Scoped(_ => service)));
}
