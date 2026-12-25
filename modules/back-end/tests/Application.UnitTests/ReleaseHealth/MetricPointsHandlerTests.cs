using System.Linq.Expressions;
using Application.Bases.Exceptions;
using Application.ReleaseHealth;
using Application.Services.ReleaseHealth;
using Domain.ReleaseHealth;

namespace Application.UnitTests.ReleaseHealth;

public class MetricPointsHandlerTests
{
    private static readonly DateTime From = new(2026, 12, 23, 10, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime To = From.AddHours(1);

    private readonly Mock<IMetricService> _metrics = new();
    private readonly Mock<IMetricSourceBindingService> _bindings = new();
    private readonly Mock<IMetricSnapshotService> _snapshots = new();
    private readonly List<MetricSourceBinding> _savedBindings = [];
    private readonly List<MetricSnapshot> _savedSnapshots = [];
    private readonly Guid _envId = Guid.NewGuid();
    private readonly Metric _metric;

    public MetricPointsHandlerTests()
    {
        _metric = new Metric(
            Guid.NewGuid(), "error_rate", "Error rate", null, null, 2, "Error percentage", Contract(), Guid.NewGuid())
        {
            Id = Guid.NewGuid()
        };

        _metrics.Setup(x => x.GetAsync(_metric.Id)).ReturnsAsync(_metric);
        _bindings
            .Setup(x => x.FindManyAsync(It.IsAny<Expression<Func<MetricSourceBinding, bool>>>()))
            .ReturnsAsync((Expression<Func<MetricSourceBinding, bool>> filter) =>
                _savedBindings.Where(filter.Compile()).ToList());
        _snapshots
            .Setup(x => x.FindManyAsync(It.IsAny<Expression<Func<MetricSnapshot, bool>>>()))
            .ReturnsAsync((Expression<Func<MetricSnapshot, bool>> filter) =>
                _savedSnapshots.Where(filter.Compile()).ToList());
    }

    private static MetricResultContract Contract() => new()
    {
        MeasurementKind = MeasurementKinds.Ratio,
        Unit = new MetricUnit { Kind = MetricUnitKinds.Percent }
    };

    private MetricSourceBinding Bind(int revision, DateTime createdAt, Guid? envId = null)
    {
        var binding = new MetricSourceBinding(
            envId ?? _envId, _metric.Id, _metric.CurrentVersionId, Guid.NewGuid(), new QueryConfiguration(), revision)
        {
            Id = Guid.NewGuid(),
            CreatedAt = createdAt
        };
        _savedBindings.Add(binding);

        return binding;
    }

    private void Collect(MetricSourceBinding binding, DateTime queriedAt, params (DateTime Time, double Value)[] points)
    {
        var list = points.Select(x => new MetricPoint(x.Time, x.Value)).ToList();
        _savedSnapshots.Add(new MetricSnapshot(binding.Id, queriedAt, null, list));
    }

    private ValueTask<ICollection<BindingPointsVm>> GetAsync()
    {
        var filter = new MetricPointFilter
        {
            From = new DateTimeOffset(From).ToUnixTimeMilliseconds(),
            To = new DateTimeOffset(To).ToUnixTimeMilliseconds()
        };

        return new GetMetricPointsHandler(_metrics.Object, _bindings.Object, _snapshots.Object)
            .Handle(
                new GetMetricPoints { EnvId = _envId, MetricId = _metric.Id, Filter = filter }, CancellationToken.None);
    }

    [Fact]
    public async Task EachBinding_HasItsOwnPoints_OldestBindingFirst()
    {
        var first = Bind(1, From.AddDays(-1));
        var second = Bind(2, From.AddMinutes(30));
        _metric.Update("Error rate", null, null, 2, "Error percentage in 1 minute", Contract(), Guid.NewGuid());
        var newVersion = Bind(1, From.AddMinutes(40));
        Bind(2, From.AddMinutes(50)); // never queried
        var otherEnv = Bind(1, From, envId: Guid.NewGuid());
        Collect(newVersion, From.AddMinutes(41), (From.AddMinutes(20), 3));
        Collect(second, From.AddMinutes(31), (From.AddMinutes(20), 2));
        Collect(first, From.AddMinutes(21), (From.AddMinutes(20), 1));
        Collect(otherEnv, From.AddMinutes(21), (From.AddMinutes(20), 9));

        var result = await GetAsync();

        Assert.Equal([first.Id, second.Id, newVersion.Id], result.Select(x => x.BindingId));
        Assert.Equal([(1, 1), (1, 2), (2, 1)], result.Select(x => (x.MetricVersion, x.Revision)));
        Assert.Equal([1, 2, 3], result.Select(x => Assert.Single(x.Points).Value));
        Assert.Equal(second.CreatedAt, result.ElementAt(1).CreatedAt);
    }

    [Fact]
    public async Task PointsReadAfterTheEndOfTheRange_AreFound()
    {
        var binding = Bind(1, From);
        Collect(binding, To.AddMinutes(1), (To, 1), (To.AddMinutes(1), 9));
        Collect(binding, To.AddMinutes(119), (To, 2));

        var points = Assert.Single(await GetAsync()).Points;

        Assert.Equal(new MetricPoint(To, 2), Assert.Single(points));
    }

    [Fact]
    public async Task WithoutData_IsEmpty_AndWithoutABinding_IsNotFound()
    {
        await Assert.ThrowsAsync<EntityNotFoundException>(async () => await GetAsync());

        Bind(1, From);

        Assert.Empty(await GetAsync());
    }

    private const long Now = 1_766_500_000_000;
    private const long SevenDays = 7 * 24 * 60 * 60 * 1000L;

    [Theory]
    [InlineData(Now - SevenDays, Now, null)]
    [InlineData(Now, Now, null)]
    [InlineData(null, Now, "from_is_required")]
    [InlineData(Now, null, "to_is_required")]
    [InlineData(0L, 1L, "from_is_invalid")]
    [InlineData(Now + 1, Now, "to_is_invalid")]
    [InlineData(Now - SevenDays - 1, Now, "to_is_invalid")]
    [InlineData(Now, long.MaxValue, "to_is_invalid")]
    [InlineData(long.MaxValue - 1, long.MaxValue, "to_is_invalid")]
    public void Range_IsRequired_InOrder_AndAtMostSevenDays(long? from, long? to, string? error)
    {
        var request = new GetMetricPoints { Filter = new MetricPointFilter { From = from, To = to } };

        var result = new GetMetricPointsValidator().Validate(request);

        Assert.Equal(error, result.Errors.Select(x => x.ErrorCode).SingleOrDefault());
    }
}
