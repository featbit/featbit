using System.Linq.Expressions;
using Application.Bases.Exceptions;
using Application.ReleaseHealth;
using Application.Services;
using Application.Services.ReleaseHealth;
using Domain.Environments;
using Domain.ReleaseHealth;

namespace Application.UnitTests.ReleaseHealth;

public class MetricMonitorHandlerTests
{
    private readonly Mock<IEnvironmentService> _environments = new();
    private readonly Mock<IMetricService> _metrics = new();
    private readonly Mock<IMetricSourceBindingService> _bindings = new();
    private readonly Mock<IFlagMetricMappingService> _mappings = new();
    private readonly Mock<IMetricMonitorService> _monitors = new();
    private readonly Guid _envId = Guid.NewGuid();
    private readonly Guid _projectId = Guid.NewGuid();
    private readonly Metric _metric;

    public MetricMonitorHandlerTests()
    {
        _metric = new Metric(
            _projectId, "error_rate", "Error rate", null, null, 2, "Error percentage", Contract(), Guid.NewGuid())
        {
            Id = Guid.NewGuid()
        };

        _environments.Setup(x => x.GetResourceDescriptorAsync(_envId))
            .ReturnsAsync(new ResourceDescriptor { Project = new IdNameKeyProps { Id = _projectId } });
        _metrics.Setup(x => x.GetAsync(_metric.Id)).ReturnsAsync(_metric);
        _bindings.Setup(x => x.GetCurrentRevisionsAsync(_envId, It.IsAny<Guid[]>())).ReturnsAsync([]);
    }

    private static MetricResultContract Contract() => new()
    {
        MeasurementKind = MeasurementKinds.Ratio,
        Unit = new MetricUnit { Kind = MetricUnitKinds.Percent }
    };

    private void SetupMonitor(MetricMonitor monitor) => _monitors
        .Setup(x => x.FindOneAsync(It.IsAny<Expression<Func<MetricMonitor, bool>>>()))
        .ReturnsAsync(monitor);

    private ValueTask<MetricMonitorVm> GetAsync() =>
        new GetMetricMonitorHandler(
                _environments.Object, _metrics.Object, _bindings.Object, _mappings.Object, _monitors.Object)
            .Handle(new GetMetricMonitor { EnvId = _envId, MetricId = _metric.Id }, CancellationToken.None);

    private ValueTask<bool> PauseAsync() =>
        new PauseMetricHandler(_environments.Object, _metrics.Object, _monitors.Object)
            .Handle(new PauseMetric { EnvId = _envId, MetricId = _metric.Id }, CancellationToken.None);

    private ValueTask<bool> ResumeAsync() =>
        new ResumeMetricHandler(_environments.Object, _metrics.Object, _monitors.Object)
            .Handle(new ResumeMetric { EnvId = _envId, MetricId = _metric.Id }, CancellationToken.None);

    [Fact]
    public async Task Pause_TheFirstTime_SavesTheStateOfTheEnvironmentAndMetric()
    {
        await PauseAsync();

        _monitors.Verify(x => x.AddOneAsync(It.Is<MetricMonitor>(m =>
            m.EnvId == _envId && m.MetricId == _metric.Id && m.IsPaused)), Times.Once);
    }

    [Fact]
    public async Task ResumeAndPauseAgain_UpdateTheSameMonitor()
    {
        var monitor = new MetricMonitor(_envId, _metric.Id) { IsPaused = true };
        SetupMonitor(monitor);

        await ResumeAsync();
        Assert.False(monitor.IsPaused);

        await PauseAsync();
        Assert.True(monitor.IsPaused);

        _monitors.Verify(x => x.UpdateAsync(monitor), Times.Exactly(2));
        _monitors.Verify(x => x.AddOneAsync(It.IsAny<MetricMonitor>()), Times.Never);
    }

    [Fact]
    public async Task PauseWhenPaused_AndResumeWhenNotPaused_WriteNothing()
    {
        await ResumeAsync();
        SetupMonitor(new MetricMonitor(_envId, _metric.Id) { IsPaused = true });
        await PauseAsync();

        _monitors.Verify(x => x.AddOneAsync(It.IsAny<MetricMonitor>()), Times.Never);
        _monitors.Verify(x => x.UpdateAsync(It.IsAny<MetricMonitor>()), Times.Never);
    }

    [Fact]
    public async Task MetricOfAnotherProject_IsNotFound()
    {
        _metric.ProjectId = Guid.NewGuid();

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

        var result = await GetAsync();

        Assert.Equal(1, result.MetricVersion);
        Assert.Equal(binding.Id, result.SourceBinding.Id);
    }

    [Fact]
    public async Task Get_WithoutABinding_StillReturnsThePausedState()
    {
        _monitors.Setup(x => x.AnyAsync(It.IsAny<Expression<Func<MetricMonitor, bool>>>())).ReturnsAsync(true);

        var result = await GetAsync();

        Assert.True(result.IsPaused);
        Assert.Null(result.MetricVersion);
        Assert.Null(result.SourceBinding);
    }
}
