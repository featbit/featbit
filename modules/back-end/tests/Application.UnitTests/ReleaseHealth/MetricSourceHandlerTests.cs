using Application.Bases;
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
        MetricSourceProviderTypes.PrometheusCompatible,
        new MetricSourceSettings(),
        null
    );

    [Fact]
    public async Task Update_ReplacesNameProviderSettingsAndCredential()
    {
        var metricSource = NewMetricSource();
        var service = new Mock<IMetricSourceService>();
        service.Setup(x => x.GetAsync(metricSource.Id)).ReturnsAsync(metricSource);
        var protector = new Mock<ICredentialProtector>();
        var handler = new UpdateMetricSourceHandler(service.Object, protector.Object);
        var settings = new MetricSourceSettings { AzureMonitor = new AzureMonitorSettings { WorkspaceId = "ws-1" } };
        var credential = new MetricSourceCredential { AzureMonitor = new AzureMonitorCredential { ClientSecret = "secret-1" } };
        protector.Setup(x => x.Protect(EnvId, credential)).Returns("encrypted-1");
        var request = new UpdateMetricSource(metricSource.Id, new MetricSourcePayload
        {
            Name = "Azure",
            ProviderType = MetricSourceProviderTypes.AzureMonitor,
            Settings = settings,
            Credential = credential
        });

        var vm = await handler.Handle(request, CancellationToken.None);

        service.Verify(x => x.UpdateAsync(metricSource), Times.Once);
        Assert.Equal("Azure", vm.Name);
        Assert.Equal(MetricSourceProviderTypes.AzureMonitor, vm.ProviderType);
        Assert.Same(settings, vm.Settings);
        Assert.Equal("encrypted-1", metricSource.Credential);
        service.Verify(x => x.UpdateKeepingCredentialAsync(It.IsAny<MetricSource>()), Times.Never);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)] // the stored credential was changed since the read
    public async Task Update_WithoutCredential_DoesNotWriteCredential(bool saved)
    {
        var metricSource = NewMetricSource();
        var service = new Mock<IMetricSourceService>();
        service.Setup(x => x.GetAsync(metricSource.Id)).ReturnsAsync(metricSource);
        service.Setup(x => x.UpdateKeepingCredentialAsync(metricSource)).ReturnsAsync(saved);
        var handler = new UpdateMetricSourceHandler(service.Object, Mock.Of<ICredentialProtector>());
        var request = new UpdateMetricSource(metricSource.Id, new MetricSourcePayload
        {
            Name = "Renamed",
            ProviderType = MetricSourceProviderTypes.PrometheusCompatible,
            Settings = new MetricSourceSettings()
        });

        var handle = handler.Handle(request, CancellationToken.None).AsTask();

        if (saved) await handle;
        else await Assert.ThrowsAsync<ConflictException>(() => handle);
        service.Verify(x => x.UpdateKeepingCredentialAsync(metricSource), Times.Once);
        service.Verify(x => x.UpdateAsync(It.IsAny<MetricSource>()), Times.Never);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Delete_RemovesMetricSource_UnlessABindingUsesIt(bool used)
    {
        var metricSource = NewMetricSource();
        var service = new Mock<IMetricSourceService>();
        service.Setup(x => x.GetAsync(metricSource.Id)).ReturnsAsync(metricSource);
        var bindings = new Mock<ISourceBindingService>();
        bindings.Setup(x => x.AnyAsync(It.IsAny<System.Linq.Expressions.Expression<Func<SourceBinding, bool>>>()))
            .ReturnsAsync(used);
        var handler = new DeleteMetricSourceHandler(service.Object, bindings.Object);

        var handle = handler.Handle(new DeleteMetricSource { Id = metricSource.Id }, CancellationToken.None).AsTask();

        if (used)
        {
            var ex = await Assert.ThrowsAsync<BusinessException>(() => handle);
            Assert.Equal(ErrorCodes.MetricSourceIsBeingUsed, ex.Message);
        }
        else
        {
            Assert.True(await handle);
        }

        service.Verify(x => x.DeleteOneAsync(metricSource.Id), used ? Times.Never : Times.Once);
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
