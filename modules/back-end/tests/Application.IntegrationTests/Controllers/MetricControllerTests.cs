using System.Net;
using System.Net.Http.Json;
using Application.Services.ReleaseHealth;
using Domain.ReleaseHealth;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moq;

namespace Application.IntegrationTests.Controllers;

[Collection(nameof(TestApp))]
[Trait("Category", "Host")]
public class MetricControllerTests
{
    private static readonly Guid ProjectId = Guid.NewGuid();
    private static readonly string BasePath = $"/api/v1/projects/{ProjectId}/release-health/metrics";
    private readonly TestApp _app;

    public MetricControllerTests(TestApp app)
    {
        _app = app;
    }

    [Fact]
    public async Task Create_StoresMetricInRouteProject_WithFirstVersion()
    {
        var service = new Mock<IMetricService>();
        service.Setup(x => x.TryAddAsync(It.IsAny<Metric>(), It.IsAny<MetricVersion>())).ReturnsAsync(true);
        using var factory = _app.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.Replace(ServiceDescriptor.Scoped(_ => service.Object))));
        using var client = await _app.CreateAuthenticatedClientAsync(factory, includeTenantContext: true);

        var response = await client.PostAsJsonAsync(BasePath, new
        {
            key = "checkout_error_rate",
            name = "Checkout error rate",
            resultSemantics = "The percentage of checkout requests that failed in the last 5 minutes.",
            resultContract = new
            {
                // fixed by the server, whatever is sent
                resultKind = "multi_series",
                measurementKind = MeasurementKinds.Ratio,
                unit = new { kind = MetricUnitKinds.Percent },
                constraints = new { maximum = 50 }
            }
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        service.Verify(x => x.TryAddAsync(
            It.Is<Metric>(m => m.ProjectId == ProjectId && m.Key == "checkout_error_rate" && m.FractionDigits == 2),
            It.Is<MetricVersion>(v =>
                v.Version == 1 &&
                v.ResultContract.ResultKind == MetricResultContract.NumericTimeSeries &&
                v.ResultContract.Unit.Scale == "zero_to_one_hundred" &&
                v.ResultContract.Constraints.Maximum == 50)), Times.Once);
    }
}
