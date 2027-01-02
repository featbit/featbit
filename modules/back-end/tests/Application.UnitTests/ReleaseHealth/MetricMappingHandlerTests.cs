using System.Linq.Expressions;
using Application.Bases;
using Application.Bases.Exceptions;
using Application.ReleaseHealth;
using Application.Services;
using Application.Services.ReleaseHealth;
using Application.Users;
using Domain.Environments;
using Domain.FeatureFlags;
using Domain.ReleaseHealth;
using Mediator;

namespace Application.UnitTests.ReleaseHealth;

public class MetricMappingHandlerTests
{
    private const string FlagKey = "checkout";

    private readonly Mock<IFeatureFlagService> _flags = new();
    private readonly Mock<IEnvironmentService> _environments = new();
    private readonly Mock<IMetricService> _metrics = new();
    private readonly Mock<IWebhookService> _webhooks = new();
    private readonly Mock<IFlagMetricMappingService> _mappings = new();
    private readonly Guid _workspaceId = Guid.NewGuid();
    private readonly Guid _envId = Guid.NewGuid();
    private readonly Guid _projectId = Guid.NewGuid();
    private readonly Guid _orgId = Guid.NewGuid();
    private readonly FeatureFlag _flag;
    private readonly Metric _metric;
    private readonly FlagMetricMapping _mapping;
    private readonly Guid _webhookId = Guid.NewGuid();
    private readonly Guid _missingWebhookId = Guid.NewGuid();

    public MetricMappingHandlerTests()
    {
        _flag = new FeatureFlag { Id = Guid.NewGuid(), EnvId = _envId, Key = FlagKey };
        _metric = Metric(_projectId);
        _mapping = new FlagMetricMapping(_envId, _flag.Id, _metric.Id, []) { Id = Guid.NewGuid() };

        _flags.Setup(x => x.GetAsync(_envId, FlagKey)).ReturnsAsync(_flag);
        _environments.Setup(x => x.GetResourceDescriptorAsync(_envId))
            .ReturnsAsync(new ResourceDescriptor
            {
                Organization = new IdNameKeyProps { Id = _orgId },
                Project = new IdNameKeyProps { Id = _projectId }
            });
        _metrics.Setup(x => x.GetAsync(_metric.Id)).ReturnsAsync(_metric);
        _webhooks.Setup(x => x.EnsureExistAsync(_orgId, It.Is<Guid[]>(ids => ids.Contains(_missingWebhookId))))
            .ThrowsAsync(new EntityNotFoundException("Webhook", _missingWebhookId.ToString()));
        _mappings.Setup(x => x.GetAsync(_mapping.Id)).ReturnsAsync(_mapping);
    }

    private static GuardRule Rule(Guid webhookId) => new() { Name = "Error rate too high", WebhookId = webhookId };

    private static Metric Metric(Guid projectId)
    {
        var contract = new MetricResultContract
        {
            MeasurementKind = MeasurementKinds.Ratio,
            Unit = new MetricUnit { Kind = MetricUnitKinds.Percent }
        };

        return new Metric(projectId, "error_rate", "Error rate", null, null, 2, "Error percentage", contract, Guid.NewGuid())
        {
            Id = Guid.NewGuid()
        };
    }

    private ValueTask<MetricMappingVm> CreateAsync(Guid metricId, params GuardRule[] rules)
    {
        var handler = new CreateMetricMappingHandler(
            _flags.Object,
            _environments.Object,
            _metrics.Object,
            _webhooks.Object,
            _mappings.Object,
            Mock.Of<ICurrentUser>(),
            Mock.Of<IPublisher>());
        var payload = new CreateMetricMappingPayload { MetricId = metricId, Rules = [..rules] };
        var request = new CreateMetricMapping(_workspaceId, _orgId, _envId, FlagKey, payload);

        return handler.Handle(request, CancellationToken.None);
    }

    private ValueTask<MetricMappingVm> UpdateRulesAsync(params GuardRule[] rules)
    {
        var handler = new UpdateGuardRulesHandler(
            _flags.Object,
            _environments.Object,
            _webhooks.Object,
            _mappings.Object,
            Mock.Of<ICurrentUser>(),
            Mock.Of<IPublisher>());
        var payload = new UpdateGuardRulesPayload { Rules = [..rules] };
        var request = new UpdateGuardRules(_workspaceId, _orgId, _envId, FlagKey, _mapping.Id, payload);

        return handler.Handle(request, CancellationToken.None);
    }

    [Fact]
    public async Task Create_LinksTheFlagToTheMetricInTheFlagsEnvironment()
    {
        var result = await CreateAsync(_metric.Id);

        Assert.Equal(_flag.Id, result.FlagId);
        Assert.Equal(_envId, result.EnvId);
        Assert.Equal(_metric.Id, result.MetricId);
        _mappings.Verify(x => x.AddOneAsync(It.Is<FlagMetricMapping>(m =>
            m.EnvId == _envId && m.FlagId == _flag.Id && m.MetricId == _metric.Id)), Times.Once);
    }

    [Fact]
    public async Task Create_WhenTheFlagAlreadyUsesTheMetric_IsRejected()
    {
        _mappings.Setup(x => x.AnyAsync(It.IsAny<Expression<Func<FlagMetricMapping, bool>>>())).ReturnsAsync(true);

        var ex = await Assert.ThrowsAsync<BusinessException>(async () => await CreateAsync(_metric.Id));

        Assert.Equal(ErrorCodes.MetricHasBeenMapped, ex.Message);
        _mappings.Verify(x => x.AddOneAsync(It.IsAny<FlagMetricMapping>()), Times.Never);
    }

    [Fact]
    public async Task Create_MetricOfAnotherProject_IsNotFound()
    {
        var other = Metric(Guid.NewGuid());
        _metrics.Setup(x => x.GetAsync(other.Id)).ReturnsAsync(other);

        await Assert.ThrowsAsync<EntityNotFoundException>(async () => await CreateAsync(other.Id));

        _mappings.Verify(x => x.AddOneAsync(It.IsAny<FlagMetricMapping>()), Times.Never);
    }

    [Fact]
    public async Task Create_WithRules_SavesThemWithTheMapping()
    {
        var result = await CreateAsync(_metric.Id, Rule(_webhookId), Rule(_webhookId));

        Assert.Equal(2, result.Rules.Count);
        _mappings.Verify(x => x.AddOneAsync(It.Is<FlagMetricMapping>(m => m.Rules.Count == 2)), Times.Once);
    }

    [Fact]
    public async Task UpdateRules_ReplacesEveryRule()
    {
        _mapping.UpdateRules([Rule(_webhookId), Rule(_webhookId)]);

        var result = await UpdateRulesAsync(Rule(_webhookId));

        Assert.Single(result.Rules);
        _mappings.Verify(x => x.UpdateAsync(It.Is<FlagMetricMapping>(m => m.Rules.Count == 1)), Times.Once);

        // no rules make it a Trend mapping
        Assert.Empty((await UpdateRulesAsync()).Rules);
    }

    [Fact]
    public async Task MissingWebhook_IsNotFound_AndNothingIsSaved()
    {
        GuardRule[] rules = [Rule(_webhookId), Rule(_missingWebhookId)];

        await Assert.ThrowsAsync<EntityNotFoundException>(async () => await CreateAsync(_metric.Id, rules));
        await Assert.ThrowsAsync<EntityNotFoundException>(async () => await UpdateRulesAsync(rules));

        _mappings.Verify(x => x.AddOneAsync(It.IsAny<FlagMetricMapping>()), Times.Never);
        _mappings.Verify(x => x.UpdateAsync(It.IsAny<FlagMetricMapping>()), Times.Never);
    }

    [Fact]
    public async Task MappingOfAnotherFlag_IsNotFound_AndNotChanged()
    {
        _mapping.FlagId = Guid.NewGuid();
        var get = new GetMetricMappingHandler(_flags.Object, _mappings.Object);
        var delete = new DeleteMetricMappingHandler(
            _flags.Object, _mappings.Object, Mock.Of<ICurrentUser>(), Mock.Of<IPublisher>());

        await Assert.ThrowsAsync<EntityNotFoundException>(async () => await get.Handle(
            new GetMetricMapping { EnvId = _envId, Key = FlagKey, Id = _mapping.Id }, CancellationToken.None));
        await Assert.ThrowsAsync<EntityNotFoundException>(async () => await delete.Handle(
            new DeleteMetricMapping { EnvId = _envId, Key = FlagKey, Id = _mapping.Id }, CancellationToken.None));

        await Assert.ThrowsAsync<EntityNotFoundException>(async () => await UpdateRulesAsync(Rule(_webhookId)));

        _mappings.Verify(x => x.DeleteOneAsync(It.IsAny<Guid>()), Times.Never);
        _mappings.Verify(x => x.UpdateAsync(It.IsAny<FlagMetricMapping>()), Times.Never);
    }
}
