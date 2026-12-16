using System.Net;
using System.Net.Http.Json;
using Application.ReleaseHealth;
using Application.Services;
using Application.Services.ReleaseHealth;
using Domain.ReleaseHealth;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moq;
using Environment = Domain.Environments.Environment;

namespace Application.IntegrationTests.Controllers;

[Collection(nameof(TestApp))]
[Trait("Category", "Host")]
public class SourceBindingControllerTests
{
    private readonly TestApp _app;

    public SourceBindingControllerTests(TestApp app)
    {
        _app = app;
    }

    [Fact]
    public async Task Save_AddsTheFirstRevision_ForTheRouteEnvironmentAndMetric()
    {
        var env = new Environment(Guid.NewGuid(), "Production", "production");
        var metric = new Metric(env.ProjectId, "checkout_error_rate", "Checkout error rate", null, null, 2)
        {
            Id = Guid.NewGuid()
        };
        var version = new MetricVersion(metric.Id, 1, "Error percentage", new MetricResultContract
        {
            MeasurementKind = MeasurementKinds.Ratio,
            Unit = new MetricUnit { Kind = MetricUnitKinds.Percent }
        }, Guid.NewGuid()) { Id = Guid.NewGuid() };
        var source = new MetricSource(env.Id, "Prometheus", MetricSourceProviderTypes.PrometheusCompatible,
            new MetricSourceSettings(), null) { Id = Guid.NewGuid() };

        var metrics = new Mock<IMetricService>();
        metrics.Setup(x => x.GetAsync(metric.Id)).ReturnsAsync(metric);
        metrics.Setup(x => x.GetCurrentVersionsAsync(It.IsAny<ICollection<Guid>>())).ReturnsAsync([version]);
        var envs = new Mock<IEnvironmentService>();
        envs.Setup(x => x.GetAsync(env.Id)).ReturnsAsync(env);
        var sources = new Mock<IMetricSourceService>();
        sources.Setup(x => x.GetAsync(source.Id)).ReturnsAsync(source);
        var bindings = new Mock<ISourceBindingService>();
        bindings.Setup(x => x.TryAddAsync(It.IsAny<SourceBinding>())).ReturnsAsync(true);
        var previewer = new Mock<IQueryPreviewer>();
        previewer.Setup(x => x.ProviderType).Returns(MetricSourceProviderTypes.PrometheusCompatible);
        previewer.Setup(x => x.PreviewAsync(It.IsAny<MetricSourceSettings>(), It.IsAny<MetricSourceCredential>(),
                It.IsAny<SourceQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new QueryPreview { Success = true });

        using var factory = _app.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.Replace(ServiceDescriptor.Scoped(_ => metrics.Object));
            services.Replace(ServiceDescriptor.Scoped(_ => envs.Object));
            services.Replace(ServiceDescriptor.Scoped(_ => sources.Object));
            services.Replace(ServiceDescriptor.Scoped(_ => bindings.Object));
            services.RemoveAll<IQueryPreviewer>();
            services.AddSingleton(previewer.Object);
        }));
        using var client = await _app.CreateAuthenticatedClientAsync(factory, includeTenantContext: true);

        var response = await client.PutAsJsonAsync(
            $"/api/v1/envs/{env.Id}/release-health/metrics/{metric.Id}/source-binding",
            new
            {
                metricVersionId = version.Id,
                metricSourceId = source.Id,
                query = new
                {
                    prometheus = new { promql = "sum(up)", queryMode = "instant", step = "5m", syncInterval = "1m" }
                }
            });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        bindings.Verify(x => x.TryAddAsync(It.Is<SourceBinding>(b =>
            b.EnvId == env.Id &&
            b.MetricId == metric.Id &&
            b.MetricVersionId == version.Id &&
            b.MetricSourceId == source.Id &&
            b.Revision == 1 &&
            b.Query.Prometheus.Step == "5m" &&
            b.Query.Prometheus.QueryMode == PrometheusQuery.RangeMode)), Times.Once);
    }
}
