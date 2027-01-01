using System.Linq.Expressions;
using Application.Bases;
using Application.Bases.Exceptions;
using Application.Bases.Models;
using Application.ReleaseHealth;
using Application.Services.ReleaseHealth;
using Application.Users;
using Domain.ReleaseHealth;
using Mediator;

namespace Application.UnitTests.ReleaseHealth;

public class SourceBindingHandlerTests
{
    private readonly Mock<IMetricSourceService> _sources = new();
    private readonly Mock<IMetricSourceBindingService> _bindings = new();
    private readonly Mock<IMetricMonitorService> _monitors = new();
    private readonly Guid _workspaceId = Guid.NewGuid();
    private readonly Guid _orgId = Guid.NewGuid();
    private readonly Guid _metricId = Guid.NewGuid();
    private readonly Guid _metricVersionId = Guid.NewGuid();
    private readonly Guid _envId = Guid.NewGuid();
    private readonly MetricSource _source;
    private readonly UpsertSourceBindingHandler _handler;
    private readonly MetricSourceBinding _current;

    public SourceBindingHandlerTests()
    {
        _source = new MetricSource(_envId, "Logs", MetricSourceProviderTypes.AzureMonitor, null, null)
        {
            Id = Guid.NewGuid()
        };
        _sources.Setup(x => x.GetAsync(_envId, _source.Id)).ReturnsAsync(_source);

        _current = new MetricSourceBinding(
            _envId, _metricId, _metricVersionId, _source.Id, Request().QueryConfiguration, revision: 3)
        {
            Id = Guid.NewGuid()
        };
        _bindings.Setup(x => x.GetCurrentMetricVersionIdAsync(_envId, _metricId)).ReturnsAsync(_metricVersionId);
        _bindings.Setup(x => x.GetCurrentAsync(_envId, _metricVersionId)).ReturnsAsync(_current);
        _handler = new UpsertSourceBindingHandler(
            Mock.Of<IMetricService>(),
            _sources.Object,
            _bindings.Object,
            _monitors.Object,
            Mock.Of<ICurrentUser>(),
            Mock.Of<IPublisher>());
    }

    private UpsertSourceBinding Request(string kql = "requests | count") =>
        new(_workspaceId, _orgId, _envId, _metricId, new SourceBindingPayload
        {
            MetricSourceId = _source.Id,
            QueryConfiguration = new QueryConfiguration
            {
                AzureMonitor = new AzureMonitorQuery { Kql = kql }, SyncInterval = "1m"
            }
        });

    [Fact]
    public async Task SameQuery_ReturnsCurrentWithoutWriting()
    {
        var result = await _handler.Handle(Request(), CancellationToken.None);

        Assert.Equal(_current.Id, result.Id);
        Assert.Equal(3, result.Revision);
        Assert.True(result.IsCurrent);
        _bindings.Verify(x => x.GetCurrentMetricVersionIdAsync(_envId, _metricId), Times.Once);
        _bindings.Verify(x => x.GetCurrentAsync(_envId, _metricVersionId), Times.Once);
        _bindings.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task ChangedQuery_AppendsTheNextRevision()
    {
        var result = await _handler.Handle(Request("traces | count"), CancellationToken.None);

        _bindings.Verify(x => x.AddOneAsync(It.Is<MetricSourceBinding>(b =>
            b.MetricVersionId == _metricVersionId && b.Revision == 4)), Times.Once);
        Assert.Equal(3, _current.Revision);
        Assert.Equal("requests | count", _current.QueryConfiguration.AzureMonitor.Kql);
        Assert.Equal(4, result.Revision);
        Assert.True(result.IsCurrent);
        Assert.Equal("traces | count", result.QueryConfiguration.AzureMonitor.Kql);
    }

    [Fact]
    public async Task NewMetricVersion_SavesTheSameConfigurationAsANewBinding()
    {
        var newMetricVersionId = Guid.NewGuid();
        _bindings.Setup(x => x.GetCurrentMetricVersionIdAsync(_envId, _metricId)).ReturnsAsync(newMetricVersionId);

        var result = await _handler.Handle(Request(), CancellationToken.None);

        Assert.Equal(_metricId, result.MetricId);
        Assert.Equal(newMetricVersionId, result.MetricVersionId);
        _bindings.Verify(x => x.GetCurrentAsync(_envId, newMetricVersionId), Times.Once);
        Assert.Equal(1, result.Revision);
        _bindings.Verify(x => x.AddOneAsync(It.Is<MetricSourceBinding>(b =>
            b.MetricVersionId == newMetricVersionId && b.Revision == 1)), Times.Once);
        _monitors.Verify(x => x.AddOneAsync(It.IsAny<MetricMonitor>()), Times.Once);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SameQuery_MakesTheMonitorWhenItIsMissing(bool hasMonitor)
    {
        _monitors.Setup(x => x.AnyAsync(It.IsAny<Expression<Func<MetricMonitor, bool>>>())).ReturnsAsync(hasMonitor);

        await _handler.Handle(Request(), CancellationToken.None);

        _monitors.Verify(x => x.AddOneAsync(It.Is<MetricMonitor>(m =>
            m.EnvId == _envId && m.MetricId == _metricId && m.IsPaused)), Times.Exactly(hasMonitor ? 0 : 1));
    }

    [Fact]
    public async Task WrongProvider_RejectsEvenAnUnchangedQuery()
    {
        _source.ProviderType = MetricSourceProviderTypes.PrometheusCompatible;
        var ex = await Assert.ThrowsAsync<BusinessException>(async () =>
            await _handler.Handle(Request(), CancellationToken.None));

        Assert.Equal(ErrorCodes.QueryProviderMismatch, ex.Message);
        _bindings.Verify(x => x.GetCurrentMetricVersionIdAsync(_envId, _metricId), Times.Once);
        _bindings.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task MissingMetric_PropagatesNotFound()
    {
        _bindings.Setup(x => x.GetCurrentMetricVersionIdAsync(_envId, _metricId))
            .ThrowsAsync(new EntityNotFoundException(nameof(Metric), _metricId.ToString()));

        await Assert.ThrowsAsync<EntityNotFoundException>(async () =>
            await _handler.Handle(Request(), CancellationToken.None));
        _bindings.Verify(x => x.GetCurrentMetricVersionIdAsync(_envId, _metricId), Times.Once);
        _bindings.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task SourceInAnotherEnvironment_IsNotFound()
    {
        _sources.Setup(x => x.GetAsync(_envId, _source.Id))
            .ThrowsAsync(new EntityNotFoundException(nameof(MetricSource), _source.Id.ToString()));

        await Assert.ThrowsAsync<EntityNotFoundException>(async () =>
            await _handler.Handle(Request(), CancellationToken.None));
        _bindings.Verify(x => x.GetCurrentMetricVersionIdAsync(_envId, _metricId), Times.Once);
        _bindings.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Get_NewVersionWithoutBinding_ReturnsNull()
    {
        var newMetricVersionId = Guid.NewGuid();
        _bindings.Setup(x => x.GetCurrentMetricVersionIdAsync(_envId, _metricId)).ReturnsAsync(newMetricVersionId);
        var handler = new GetSourceBindingHandler(_bindings.Object);
        var request = new GetSourceBinding { EnvId = _envId, MetricId = _metricId };

        var result = await handler.Handle(request, CancellationToken.None);

        Assert.Null(result);
        _bindings.Verify(x => x.GetCurrentAsync(_envId, newMetricVersionId), Times.Once);
    }

    [Fact]
    public async Task History_UsesEachVersionsLatestRevisionEvenWhenOffPage()
    {
        var otherVersionId = Guid.NewGuid();
        var other = new MetricSourceBinding(
            _envId, _metricId, otherVersionId, _source.Id, Request().QueryConfiguration, revision: 1);
        var filter = new MetricFilter { PageIndex = 1, PageSize = 2 };
        _bindings.Setup(x => x.GetHistoryAsync(_envId, _metricId, filter))
            .ReturnsAsync(new PagedResult<MetricSourceBinding>(6, [_current, other]));
        _bindings.Setup(x => x.GetCurrentRevisionsAsync(_envId, new[] { _metricVersionId, otherVersionId }))
            .ReturnsAsync(new Dictionary<Guid, int> { [_metricVersionId] = 5, [otherVersionId] = 1 });
        var handler = new GetBindingHistoryHandler(_bindings.Object);
        var request = new GetBindingHistory { EnvId = _envId, MetricId = _metricId, Filter = filter };

        var result = await handler.Handle(request, CancellationToken.None);

        Assert.Equal(6, result.TotalCount);
        Assert.False(result.Items[0].IsCurrent);
        Assert.True(result.Items[1].IsCurrent);
    }

    [Fact]
    public async Task History_NoBindings_ReturnsEmptyPageWithoutLookingUpMetric()
    {
        var filter = new MetricFilter();
        _bindings.Setup(x => x.GetHistoryAsync(_envId, _metricId, filter))
            .ReturnsAsync(new PagedResult<MetricSourceBinding>(0, []));
        var handler = new GetBindingHistoryHandler(_bindings.Object);
        var request = new GetBindingHistory { EnvId = _envId, MetricId = _metricId, Filter = filter };

        var result = await handler.Handle(request, CancellationToken.None);

        Assert.Equal(0, result.TotalCount);
        Assert.Empty(result.Items);
        _bindings.Verify(x => x.GetHistoryAsync(_envId, _metricId, filter), Times.Once);
        _bindings.VerifyNoOtherCalls();
    }
}
