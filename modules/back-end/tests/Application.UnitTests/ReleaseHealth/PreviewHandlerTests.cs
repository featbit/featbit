using Application.Bases;
using Application.Bases.Exceptions;
using Application.ReleaseHealth;
using Application.Services;
using Application.Services.ReleaseHealth;
using Domain.Environments;
using Domain.ReleaseHealth;

namespace Application.UnitTests.ReleaseHealth;

public class PreviewHandlerTests
{
    private readonly Guid _envId = Guid.NewGuid();
    private readonly Metric _metric;
    private readonly MetricSource _source;
    private readonly Mock<IMetricService> _metrics = new();
    private readonly Mock<IMetricSourceService> _sources = new();
    private readonly Mock<IConnectionTester> _tester = new();
    private readonly PreviewSourceBindingHandler _handler;

    public PreviewHandlerTests()
    {
        var contract = new MetricResultContract
        {
            MeasurementKind = MeasurementKinds.Ratio,
            Unit = new MetricUnit { Kind = MetricUnitKinds.Percent },
            Constraints = new MetricConstraints { Maximum = 50 }
        };
        _metric = new Metric(Guid.NewGuid(), "errors", "Errors", null, null, 2, "Error percentage", contract, Guid.Empty)
        {
            Id = Guid.NewGuid()
        };
        var environments = new Mock<IEnvironmentService>();
        environments.Setup(x => x.GetResourceDescriptorAsync(_envId))
            .ReturnsAsync(new ResourceDescriptor { Project = new IdNameKeyProps { Id = _metric.ProjectId } });
        _metrics.Setup(x => x.GetAsync(_metric.ProjectId, _metric.Id)).ReturnsAsync(_metric);

        _source = new MetricSource(_envId, "Logs", MetricSourceProviderTypes.AzureMonitor, null, null)
        {
            Id = Guid.NewGuid()
        };
        _sources.Setup(x => x.GetAsync(_envId, _source.Id)).ReturnsAsync(_source);

        _tester.Setup(x => x.ProviderType).Returns(MetricSourceProviderTypes.AzureMonitor);
        _handler = new PreviewSourceBindingHandler(
            environments.Object, _metrics.Object, _sources.Object, Mock.Of<ICredentialProtector>(), [_tester.Object]);
    }

    private PreviewSourceBinding Request() =>
        new(_envId, _metric.Id, new SourceBindingPayload
        {
            MetricSourceId = _source.Id,
            QueryConfiguration = new QueryConfiguration
            {
                AzureMonitor = new AzureMonitorQuery { Kql = "requests | summarize avg(duration) by bin(timestamp, 1m)" },
                SyncInterval = "1m"
            }
        });

    private void Returns(params double[] values)
    {
        var points = values.Select((x, i) => new MetricPoint(DateTime.UnixEpoch.AddMinutes(i), x)).ToList();
        _tester.Setup(x => x.PreviewAsync(
                _source.Settings, null, It.IsAny<QueryConfiguration>(), It.IsAny<DateTime>(), It.IsAny<DateTime>(),
                CancellationToken.None))
            .ReturnsAsync(PreviewResult.Ok(points));
    }

    [Fact]
    public async Task ValuesWithinTheContract_Succeed()
    {
        Returns(0, 12.5, 50);

        var result = await _handler.Handle(Request(), CancellationToken.None);

        Assert.True(result.Success);
        Assert.Null(result.Reason);
        Assert.Equal([0, 12.5, 50], result.Points.Select(x => x.Value));
    }

    [Fact]
    public async Task ValueAboveTheMaximum_FailsWithThePoints()
    {
        Returns(10, 50.1);

        var result = await _handler.Handle(Request(), CancellationToken.None);

        Assert.False(result.Success);
        Assert.Equal(PreviewReasons.ValueOutOfRange, result.Reason);
        Assert.Equal(2, result.Points.Count);
    }

    [Fact]
    public async Task NonFiniteValue_FailsWithoutPoints()
    {
        Returns(10, double.NaN);

        var result = await _handler.Handle(Request(), CancellationToken.None);

        Assert.False(result.Success);
        Assert.Equal(PreviewReasons.NonFiniteValue, result.Reason);
        Assert.Empty(result.Points);
    }

    [Fact]
    public async Task WrongProvider_IsRejectedWithoutQuerying()
    {
        _source.ProviderType = MetricSourceProviderTypes.PrometheusCompatible;

        var ex = await Assert.ThrowsAsync<BusinessException>(async () =>
            await _handler.Handle(Request(), CancellationToken.None));

        Assert.Equal(ErrorCodes.QueryProviderMismatch, ex.Message);
        _tester.Verify(x => x.PreviewAsync(
            It.IsAny<MetricSourceSettings>(), It.IsAny<MetricSourceCredential>(), It.IsAny<QueryConfiguration>(),
            It.IsAny<DateTime>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task SourceInAnotherEnvironment_IsNotFound()
    {
        _sources.Setup(x => x.GetAsync(_envId, _source.Id))
            .ThrowsAsync(new EntityNotFoundException(nameof(MetricSource), _source.Id.ToString()));

        await Assert.ThrowsAsync<EntityNotFoundException>(async () =>
            await _handler.Handle(Request(), CancellationToken.None));
    }

    [Fact]
    public async Task MetricInAnotherProject_IsNotFound()
    {
        _metrics.Setup(x => x.GetAsync(_metric.ProjectId, _metric.Id))
            .ThrowsAsync(new EntityNotFoundException(nameof(Metric), _metric.Id.ToString()));

        await Assert.ThrowsAsync<EntityNotFoundException>(async () =>
            await _handler.Handle(Request(), CancellationToken.None));
    }
}
