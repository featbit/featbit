using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Application.Services;
using Application.Services.ReleaseHealth;
using Domain.AuditLogs;
using Domain.ReleaseHealth;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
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
    private readonly Mock<IAuditLogService> _auditLogs = new();

    public MetricSourceControllerTests(TestApp app)
    {
        _app = app;
    }

    [Fact]
    public async Task Create_StoresMetricSourceInRouteEnvironment_WithEncryptedCredential()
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
            !c.Credential.Contains("S3cr3t-Value") &&
            DecryptPassword(factory, c) == "S3cr3t-Value")), Times.Once);
        Assert.DoesNotContain("S3cr3t-Value", await response.Content.ReadAsStringAsync());
        _auditLogs.Verify(x => x.AddOneAsync(It.Is<AuditLog>(log =>
            log.CreatorId == TestUser.Id &&
            log.Keyword == "Production Prometheus" &&
            !log.DataChange.Current.Contains("S3cr3t-Value"))), Times.Once);
    }

    [Fact]
    public async Task Test_UsesDecryptedCredential_AndReturnsReason()
    {
        var service = new Mock<IMetricSourceService>();
        using var factory = CreateFactory(service.Object);
        using var client = await _app.CreateAuthenticatedClientAsync(factory, includeTenantContext: true);
        // a token with a line break is refused before anything is sent, but only once it has been decrypted
        var credential = factory.Services.GetRequiredService<ICredentialProtector>().Protect(
            TestWorkspace.Id, new MetricSourceCredential { Prometheus = new PrometheusCredential { Token = "token\n" } });
        var settings = new MetricSourceSettings
        {
            Prometheus = new PrometheusSettings
            {
                Endpoint = "https://prometheus.example.com",
                Authentication = new PrometheusAuthentication { Type = PrometheusAuthenticationTypes.BearerToken }
            }
        };
        var id = Guid.NewGuid();
        service.Setup(x => x.GetAsync(TestWorkspace.Id, id)).ReturnsAsync(new MetricSource(
            TestWorkspace.Id, "Prometheus", MetricSourceProviderTypes.PrometheusCompatible, settings, credential));

        var response = await client.PostAsync($"{BasePath}/{id}/test", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("""{"success":false,"reason":"AuthenticationFailed"}""", await response.Content.ReadAsStringAsync());
    }

    private Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> CreateFactory(
        IMetricSourceService service) =>
        _app.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ReleaseHealth:CredentialKey", Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)));
            builder.ConfigureTestServices(services =>
            {
                services.Replace(ServiceDescriptor.Scoped(_ => service));
                services.Replace(ServiceDescriptor.Scoped(_ => _auditLogs.Object));
            });
        });

    private static string DecryptPassword(
        Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> factory, MetricSource metricSource) =>
        factory.Services.GetRequiredService<ICredentialProtector>()
            .Unprotect(metricSource.EnvId, metricSource.Credential).Prometheus.Password;
}
