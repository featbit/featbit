using Application.Bases.Exceptions;
using Application.ReleaseHealth;
using Application.Services.ReleaseHealth;
using Domain.ReleaseHealth;

namespace Application.UnitTests.ReleaseHealth;

public class MetricSourceHandlerTests
{
    private static readonly Guid EnvId = Guid.NewGuid();

    private static MetricSource NewMetricSource() => new(
        EnvId,
        "Prometheus",
        MetricSourceProviderTypes.PrometheusCompatible
    );

    [Fact]
    public async Task Create_AddsTrimmedMetricSourceToRouteEnvironment()
    {
        var service = new Mock<IMetricSourceService>();
        var handler = new CreateMetricSourceHandler(service.Object);
        var request = new CreateMetricSource(EnvId, new MetricSourcePayload
        {
            Name = "  Prometheus  ",
            ProviderType = MetricSourceProviderTypes.PrometheusCompatible
        });

        var vm = await handler.Handle(request, CancellationToken.None);

        service.Verify(x => x.AddOneAsync(It.Is<MetricSource>(c =>
            c.EnvId == EnvId &&
            c.Name == "Prometheus")), Times.Once);
        Assert.Equal(EnvId, vm.EnvId);
        Assert.Equal("Prometheus", vm.Name);
        Assert.Equal(MetricSourceProviderTypes.PrometheusCompatible, vm.ProviderType);
    }

    [Fact]
    public async Task Update_ReplacesNameAndProvider()
    {
        var metricSource = NewMetricSource();
        var service = new Mock<IMetricSourceService>();
        service.Setup(x => x.GetAsync(metricSource.Id)).ReturnsAsync(metricSource);
        var handler = new UpdateMetricSourceHandler(service.Object);
        var request = new UpdateMetricSource(metricSource.Id, new MetricSourcePayload
        {
            Name = "Azure",
            ProviderType = MetricSourceProviderTypes.AzureMonitor
        });

        var vm = await handler.Handle(request, CancellationToken.None);

        service.Verify(x => x.UpdateAsync(metricSource), Times.Once);
        Assert.Equal("Azure", vm.Name);
        Assert.Equal(MetricSourceProviderTypes.AzureMonitor, vm.ProviderType);
    }

    [Fact]
    public async Task Delete_RemovesMetricSource()
    {
        var metricSource = NewMetricSource();
        var service = new Mock<IMetricSourceService>();
        service.Setup(x => x.GetAsync(metricSource.Id)).ReturnsAsync(metricSource);
        var handler = new DeleteMetricSourceHandler(service.Object);

        var success = await handler.Handle(
            new DeleteMetricSource { Id = metricSource.Id },
            CancellationToken.None
        );

        Assert.True(success);
        service.Verify(x => x.DeleteOneAsync(metricSource.Id), Times.Once);
        service.Verify(x => x.UpdateAsync(It.IsAny<MetricSource>()), Times.Never);
    }

    [Fact]
    public async Task Get_MissingMetricSource_PropagatesNotFound()
    {
        var id = Guid.NewGuid();
        var service = new Mock<IMetricSourceService>();
        service.Setup(x => x.GetAsync(id))
            .ThrowsAsync(new EntityNotFoundException(nameof(MetricSource), id.ToString()));
        var handler = new GetMetricSourceHandler(service.Object);

        await Assert.ThrowsAsync<EntityNotFoundException>(async () =>
            await handler.Handle(new GetMetricSource { Id = id }, CancellationToken.None));
    }

    [Fact]
    public async Task GetList_MapsMetricSourcesToViewModels()
    {
        var metricSource = NewMetricSource();
        var service = new Mock<IMetricSourceService>();
        service.Setup(x => x.GetListAsync(EnvId)).ReturnsAsync([metricSource]);
        var handler = new GetMetricSourcesHandler(service.Object);

        var vms = await handler.Handle(new GetMetricSources { EnvId = EnvId }, CancellationToken.None);

        var vm = Assert.Single(vms);
        Assert.Equal(metricSource.Id, vm.Id);
        Assert.Equal(metricSource.Name, vm.Name);
    }
}
