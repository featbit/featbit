using System.Linq.Expressions;
using Application.Bases.Exceptions;
using Application.ReleaseHealth;
using Application.Services.ReleaseHealth;
using Application.Users;
using Domain.ReleaseHealth;
using Mediator;

namespace Application.UnitTests.ReleaseHealth;

public class MetricMonitorHandlerTests
{
    private readonly Mock<IMetricService> _metrics = new();
    private readonly Mock<IMetricSourceBindingService> _bindings = new();
    private readonly Mock<IFlagMetricMappingService> _mappings = new();
    private readonly Mock<IMetricMonitorService> _monitors = new();
    private readonly Guid _envId = Guid.NewGuid();
    private readonly Metric _metric;

    public MetricMonitorHandlerTests()
    {
        _metric = new Metric(
            Guid.NewGuid(), "error_rate", "Error rate", null, null, 2, "Error percentage", Contract(), Guid.NewGuid())
        {
            Id = Guid.NewGuid()
        };

        _metrics.Setup(x => x.GetAsync(_metric.Id)).ReturnsAsync(_metric);
    }

    private static MetricResultContract Contract() => new()
    {
        MeasurementKind = MeasurementKinds.Ratio,
        Unit = new MetricUnit { Kind = MetricUnitKinds.Percent }
    };

    private ValueTask<MetricMonitorVm> GetAsync() =>
        new GetMetricMonitorHandler(_metrics.Object, _bindings.Object, _mappings.Object, _monitors.Object)
            .Handle(new GetMetricMonitor { EnvId = _envId, MetricId = _metric.Id }, CancellationToken.None);

    private ValueTask<bool> PauseAsync() =>
        new PauseMetricHandler(_metrics.Object, _monitors.Object, Mock.Of<ICurrentUser>(), Mock.Of<IPublisher>())
            .Handle(new PauseMetric { EnvId = _envId, MetricId = _metric.Id }, CancellationToken.None);

    private ValueTask<bool> ResumeAsync() =>
        new ResumeMetricHandler(_metrics.Object, _monitors.Object, Mock.Of<ICurrentUser>(), Mock.Of<IPublisher>())
            .Handle(new ResumeMetric { EnvId = _envId, MetricId = _metric.Id }, CancellationToken.None);

    [Fact]
    public async Task ResumeAndPause_UpdateTheMonitor()
    {
        var monitor = new MetricMonitor(_envId, _metric.Id);
        _monitors.Setup(x => x.FindOneAsync(It.IsAny<Expression<Func<MetricMonitor, bool>>>())).ReturnsAsync(monitor);

        await ResumeAsync();
        Assert.False(monitor.IsPaused);

        await PauseAsync();
        Assert.True(monitor.IsPaused);

        _monitors.Verify(x => x.UpdateAsync(monitor), Times.Exactly(2));
    }

    [Fact]
    public async Task WithoutABinding_IsNotFound()
    {
        await Assert.ThrowsAsync<EntityNotFoundException>(async () => await GetAsync());
        await Assert.ThrowsAsync<EntityNotFoundException>(async () => await PauseAsync());
        await Assert.ThrowsAsync<EntityNotFoundException>(async () => await ResumeAsync());

        _monitors.Verify(x => x.AddOneAsync(It.IsAny<MetricMonitor>()), Times.Never);
    }

    [Fact]
    public async Task Get_AfterANewMetricVersion_ReturnsTheBindingOfTheOlderVersionInUse()
    {
        var first = _metric.GetCurrentVersion();
        _metric.Update("Error rate", null, null, 2, "Error percentage in 1 minute", Contract(), Guid.NewGuid());
        var binding = new MetricSourceBinding(
            _envId, _metric.Id, first.Id, Guid.NewGuid(), new QueryConfiguration(), revision: 3)
        {
            Id = Guid.NewGuid()
        };
        _bindings.Setup(x => x.GetCurrentRevisionsAsync(_envId, It.IsAny<Guid[]>()))
            .ReturnsAsync(new Dictionary<Guid, int> { [first.Id] = 3 });
        _bindings.Setup(x => x.GetCurrentAsync(_envId, first.Id)).ReturnsAsync(binding);
        _monitors.Setup(x => x.FindOneAsync(It.IsAny<Expression<Func<MetricMonitor, bool>>>()))
            .ReturnsAsync(new MetricMonitor(_envId, _metric.Id));

        var result = await GetAsync();

        Assert.True(result.IsPaused);
        Assert.Equal(1, result.MetricVersion);
        Assert.Equal(binding.Id, result.SourceBinding.Id);
    }
}
