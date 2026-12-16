using Application.Bases;
using Application.Bases.Exceptions;
using Application.ReleaseHealth;
using Application.Services;
using Application.Services.ReleaseHealth;
using Application.Users;
using Domain.ReleaseHealth;
using Environment = Domain.Environments.Environment;

namespace Application.UnitTests.ReleaseHealth;

public class SourceBindingHandlerTests
{
    private readonly Environment _env = new(Guid.NewGuid(), "Production", "production");
    private readonly Metric _metric;
    private readonly MetricVersion _version;
    private readonly MetricSource _source;

    private readonly Mock<IMetricService> _metrics = new();
    private readonly Mock<IEnvironmentService> _envs = new();
    private readonly Mock<IMetricSourceService> _sources = new();
    private readonly Mock<ISourceBindingService> _bindings = new();
    private readonly Mock<IQueryPreviewer> _previewer = new();

    public SourceBindingHandlerTests()
    {
        _metric = new Metric(_env.ProjectId, "checkout_error_rate", "Checkout error rate", null, null, 2)
        {
            Id = Guid.NewGuid()
        };
        _version = new MetricVersion(_metric.Id, 1, "Error percentage", new MetricResultContract
        {
            MeasurementKind = MeasurementKinds.Ratio,
            Unit = new MetricUnit { Kind = MetricUnitKinds.Percent }
        }, Guid.NewGuid()) { Id = Guid.NewGuid() };
        _source = new MetricSource(_env.Id, "Prometheus", MetricSourceProviderTypes.PrometheusCompatible,
            new MetricSourceSettings(), null) { Id = Guid.NewGuid() };

        _metrics.Setup(x => x.GetAsync(_metric.Id)).ReturnsAsync(_metric);
        _metrics.Setup(x => x.GetCurrentVersionsAsync(It.IsAny<ICollection<Guid>>())).ReturnsAsync([_version]);
        _envs.Setup(x => x.GetAsync(_env.Id)).ReturnsAsync(_env);
        _sources.Setup(x => x.GetAsync(_source.Id)).ReturnsAsync(_source);
        _bindings.Setup(x => x.TryAddAsync(It.IsAny<SourceBinding>())).ReturnsAsync(true);
        _previewer.Setup(x => x.ProviderType).Returns(MetricSourceProviderTypes.PrometheusCompatible);
        Preview(new QueryPreview { Success = true, Points = [new MetricPoint(DateTime.UtcNow, 2.5)] });
    }

    private void Preview(QueryPreview preview) => _previewer
        .Setup(x => x.PreviewAsync(It.IsAny<MetricSourceSettings>(), It.IsAny<MetricSourceCredential>(),
            It.IsAny<SourceQuery>(), It.IsAny<CancellationToken>()))
        .ReturnsAsync(preview);

    private static SourceQuery Query(string promql = "100 * sum(rate(errors[5m])) / sum(rate(requests[5m]))") => new()
    {
        Prometheus = new PrometheusQuery { Promql = promql, Step = "1m", SyncInterval = "1m" }
    };

    private SaveSourceBinding Request(SourceQuery query = null, Guid? versionId = null, Guid? sourceId = null) =>
        new(_env.Id, _metric.Id, new SourceBindingPayload
        {
            MetricVersionId = versionId ?? _version.Id,
            MetricSourceId = sourceId ?? _source.Id,
            Query = query ?? Query()
        });

    private SourceBinding Current(int revision, SourceQuery query) =>
        new(_env.Id, _metric.Id, _version.Id, _source.Id, revision, query, Guid.NewGuid()) { Id = Guid.NewGuid() };

    private Task<SourceBindingVm> SaveAsync(SaveSourceBinding request)
    {
        var checks = new SourceBindingChecks(
            _metrics.Object, _envs.Object, _sources.Object, Mock.Of<ICredentialProtector>(), [_previewer.Object]);
        var handler = new SaveSourceBindingHandler(
            checks, _bindings.Object, Mock.Of<ICurrentUser>(x => x.Id == Guid.NewGuid()));

        return handler.Handle(request, CancellationToken.None).AsTask();
    }

    [Fact]
    public async Task Save_First_AddsRevisionOne()
    {
        var binding = await SaveAsync(Request());

        Assert.Equal(1, binding.Revision);
        _bindings.Verify(x => x.TryAddAsync(It.Is<SourceBinding>(b =>
            b.EnvId == _env.Id && b.MetricVersionId == _version.Id && b.MetricSourceId == _source.Id &&
            b.Revision == 1)), Times.Once);
    }

    [Fact]
    public async Task Save_SameSourceAndQuery_ReturnsTheCurrentRevision_WithoutQuerying()
    {
        var current = Current(3, Query());
        _bindings.Setup(x => x.GetCurrentAsync(_env.Id, _version.Id)).ReturnsAsync(current);

        var binding = await SaveAsync(Request());

        Assert.Equal(current.Id, binding.Id);
        _bindings.Verify(x => x.TryAddAsync(It.IsAny<SourceBinding>()), Times.Never);
        _previewer.Verify(x => x.PreviewAsync(It.IsAny<MetricSourceSettings>(), It.IsAny<MetricSourceCredential>(),
            It.IsAny<SourceQuery>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Save_ChangedQuery_AddsTheNextRevision_OrConflicts(bool added)
    {
        _bindings.Setup(x => x.GetCurrentAsync(_env.Id, _version.Id)).ReturnsAsync(Current(3, Query("sum(up)")));
        _bindings.Setup(x => x.TryAddAsync(It.IsAny<SourceBinding>())).ReturnsAsync(added);

        var save = SaveAsync(Request());

        if (added) Assert.Equal(4, (await save).Revision);
        else await Assert.ThrowsAsync<ConflictException>(() => save);
        _bindings.Verify(x => x.TryAddAsync(It.Is<SourceBinding>(b => b.Revision == 4)), Times.Once);
    }

    [Fact]
    public async Task Save_AVersionThatIsNoLongerCurrent_Conflicts()
    {
        await Assert.ThrowsAsync<ConflictException>(() => SaveAsync(Request(versionId: Guid.NewGuid())));
    }

    [Fact]
    public async Task Save_AMetricSourceOfAnotherEnvironment_IsNotFound()
    {
        var other = new MetricSource(Guid.NewGuid(), "Other", MetricSourceProviderTypes.PrometheusCompatible,
            new MetricSourceSettings(), null) { Id = Guid.NewGuid() };
        _sources.Setup(x => x.GetAsync(other.Id)).ReturnsAsync(other);

        await Assert.ThrowsAsync<EntityNotFoundException>(() => SaveAsync(Request(sourceId: other.Id)));
    }

    [Fact]
    public async Task Save_AMetricOfAnotherProject_IsNotFound()
    {
        _metric.ProjectId = Guid.NewGuid();

        await Assert.ThrowsAsync<EntityNotFoundException>(() => SaveAsync(Request()));
    }

    [Fact]
    public async Task Save_AQueryForAnotherProvider_IsNotSupported()
    {
        _source.ProviderType = MetricSourceProviderTypes.AzureMonitor;

        var ex = await Assert.ThrowsAsync<BusinessException>(() => SaveAsync(Request()));
        Assert.Equal(ErrorCodes.ProviderNotSupported, ex.Message);
    }

    [Theory]
    [InlineData(150)] // a percent can't pass 100
    [InlineData(-1)]
    public async Task Save_AValueOutsideTheContract_IsRefused(double value)
    {
        Preview(new QueryPreview { Success = true, Points = [new MetricPoint(DateTime.UtcNow, value)] });

        var ex = await Assert.ThrowsAsync<BusinessException>(() => SaveAsync(Request()));
        Assert.Equal(ErrorCodes.QueryPreviewFailed, ex.Message);
        _bindings.Verify(x => x.TryAddAsync(It.IsAny<SourceBinding>()), Times.Never);
    }

    [Fact]
    public async Task Save_NoDataYet_IsAllowed()
    {
        Preview(new QueryPreview { Success = true });

        var binding = await SaveAsync(Request());

        Assert.Equal(1, binding.Revision);
    }

    [Fact]
    public async Task Preview_ReportsAValueOutsideTheContract()
    {
        Preview(new QueryPreview { Success = true, Points = [new MetricPoint(DateTime.UtcNow, 150)] });
        var checks = new SourceBindingChecks(
            _metrics.Object, _envs.Object, _sources.Object, Mock.Of<ICredentialProtector>(), [_previewer.Object]);
        var request = new PreviewSourceBinding(_env.Id, _metric.Id, Request());

        var preview = await new PreviewSourceBindingHandler(checks).Handle(request, CancellationToken.None);

        Assert.False(preview.Success);
        Assert.Equal(QueryPreviewReasons.ValueOutOfRange, preview.Reason);
    }
}
