using System.Linq.Expressions;
using Application.Bases;
using Application.Bases.Exceptions;
using Application.ReleaseHealth;
using Application.Services;
using Application.Services.ReleaseHealth;
using Domain.Environments;
using Domain.FeatureFlags;
using Domain.ReleaseHealth;

namespace Application.UnitTests.ReleaseHealth;

public class MetricMappingHandlerTests
{
    private const string FlagKey = "checkout";

    private readonly Mock<IFeatureFlagService> _flags = new();
    private readonly Mock<IEnvironmentService> _environments = new();
    private readonly Mock<IMetricService> _metrics = new();
    private readonly Mock<IFlagMetricMappingService> _mappings = new();
    private readonly Guid _envId = Guid.NewGuid();
    private readonly Guid _projectId = Guid.NewGuid();
    private readonly FeatureFlag _flag;
    private readonly Metric _metric;
    private readonly FlagMetricMapping _mapping;

    public MetricMappingHandlerTests()
    {
        _flag = new FeatureFlag { Id = Guid.NewGuid(), EnvId = _envId, Key = FlagKey };
        _metric = Metric(_projectId);
        _mapping = new FlagMetricMapping(_envId, _flag.Id, _metric.Id) { Id = Guid.NewGuid() };

        _flags.Setup(x => x.GetAsync(_envId, FlagKey)).ReturnsAsync(_flag);
        _environments.Setup(x => x.GetResourceDescriptorAsync(_envId))
            .ReturnsAsync(new ResourceDescriptor { Project = new IdNameKeyProps { Id = _projectId } });
        _metrics.Setup(x => x.GetAsync(_metric.Id)).ReturnsAsync(_metric);
        _mappings.Setup(x => x.GetAsync(_mapping.Id)).ReturnsAsync(_mapping);
    }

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

    private ValueTask<MetricMappingVm> CreateAsync(Guid metricId)
    {
        var handler = new CreateMetricMappingHandler(
            _flags.Object, _environments.Object, _metrics.Object, _mappings.Object);
        var request = new CreateMetricMapping(
            _envId, FlagKey, new CreateMetricMappingPayload { MetricId = metricId });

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
    public async Task MappingOfAnotherFlag_IsNotFound_AndNotDeleted()
    {
        _mapping.FlagId = Guid.NewGuid();
        var get = new GetMetricMappingHandler(_flags.Object, _mappings.Object);
        var delete = new DeleteMetricMappingHandler(_flags.Object, _mappings.Object);

        await Assert.ThrowsAsync<EntityNotFoundException>(async () => await get.Handle(
            new GetMetricMapping { EnvId = _envId, Key = FlagKey, Id = _mapping.Id }, CancellationToken.None));
        await Assert.ThrowsAsync<EntityNotFoundException>(async () => await delete.Handle(
            new DeleteMetricMapping { EnvId = _envId, Key = FlagKey, Id = _mapping.Id }, CancellationToken.None));

        _mappings.Verify(x => x.DeleteOneAsync(It.IsAny<Guid>()), Times.Never);
    }
}
