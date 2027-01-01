using Application.Bases;
using Application.Bases.Exceptions;
using Application.ReleaseHealth;
using Application.Services.ReleaseHealth;
using Application.Users;
using Domain.ReleaseHealth;

namespace Application.UnitTests.ReleaseHealth;

public class MetricHandlerTests
{
    private static readonly ICurrentUser CurrentUser = Mock.Of<ICurrentUser>(x => x.Id == Guid.NewGuid());

    private static MetricResultContract Contract() => new()
    {
        MeasurementKind = MeasurementKinds.Ratio,
        Unit = new MetricUnit { Kind = MetricUnitKinds.Percent }
    };

    private static CreateMetricPayload Payload(string resultSemantics = "Error percentage") => new()
    {
        Key = "checkout_error_rate",
        Name = "Checkout error rate",
        ResultSemantics = resultSemantics,
        ResultContract = Contract()
    };

    private static (Metric, Mock<IMetricService>) Stored()
    {
        var metric = new Metric(
            Guid.NewGuid(), "checkout_error_rate", "Checkout error rate", null, null, 2, "Error percentage", Contract(),
            Guid.NewGuid()
        );
        var service = new Mock<IMetricService>();
        service.Setup(x => x.GetAsync(metric.ProjectId, metric.Id)).ReturnsAsync(metric);

        return (metric, service);
    }

    [Fact]
    public async Task Create_WithAUsedKey_ThrowsKeyHasBeenUsed()
    {
        var service = new Mock<IMetricService>();
        service.Setup(x => x.AnyAsync(It.IsAny<System.Linq.Expressions.Expression<Func<Metric, bool>>>()))
            .ReturnsAsync(true);
        var handler = new CreateMetricHandler(service.Object, CurrentUser);

        var ex = await Assert.ThrowsAsync<BusinessException>(async () =>
            await handler.Handle(new CreateMetric(Guid.NewGuid(), Payload()), CancellationToken.None));

        Assert.Equal(ErrorCodes.KeyHasBeenUsed, ex.Message);
        service.Verify(x => x.AddOneAsync(It.IsAny<Metric>()), Times.Never);
    }

    [Fact]
    public async Task Update_WithTheSameResult_KeepsTheVersion()
    {
        var (metric, service) = Stored();
        var handler = new UpdateMetricHandler(service.Object, CurrentUser);
        var payload = Payload();
        payload.Name = "Renamed";

        var vm = await handler.Handle(new UpdateMetric(metric.ProjectId, metric.Id, payload), CancellationToken.None);

        Assert.Equal("Renamed", vm.Name);
        Assert.Equal(1, vm.CurrentVersion.Version);
        Assert.Single(vm.Versions);
        service.Verify(x => x.UpdateAsync(metric), Times.Once);
    }

    [Fact]
    public async Task Update_WithANewResult_AddsTheNextVersion()
    {
        var (metric, service) = Stored();
        var handler = new UpdateMetricHandler(service.Object, CurrentUser);

        var vm = await handler.Handle(
            new UpdateMetric(metric.ProjectId, metric.Id, Payload("Error percentage in 1 minute")), CancellationToken.None);

        Assert.Equal(2, vm.CurrentVersion.Version);
        Assert.Equal(2, vm.Versions.Count);
        service.Verify(x => x.UpdateAsync(metric), Times.Once);
    }
}
