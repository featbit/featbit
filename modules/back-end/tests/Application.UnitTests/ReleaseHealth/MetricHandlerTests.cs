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
        var metric = new Metric(Guid.NewGuid(), "checkout_error_rate", "Checkout error rate", null, null, 2);
        var version = new MetricVersion(metric.Id, 1, "Error percentage", Contract(), Guid.NewGuid());
        var service = new Mock<IMetricService>();
        service.Setup(x => x.GetAsync(metric.Id)).ReturnsAsync(metric);
        service.Setup(x => x.GetVersionsAsync(metric.Id)).ReturnsAsync([version]);

        return (metric, service);
    }

    [Fact]
    public async Task Create_WithAUsedKey_ThrowsKeyHasBeenUsed()
    {
        var service = new Mock<IMetricService>();
        service.Setup(x => x.TryAddAsync(It.IsAny<Metric>(), It.IsAny<MetricVersion>())).ReturnsAsync(false);
        var handler = new CreateMetricHandler(service.Object, CurrentUser);

        var ex = await Assert.ThrowsAsync<BusinessException>(async () =>
            await handler.Handle(new CreateMetric(Guid.NewGuid(), Payload()), CancellationToken.None));

        Assert.Equal(ErrorCodes.KeyHasBeenUsed, ex.Message);
    }

    [Fact]
    public async Task Update_WithTheSameResult_KeepsTheVersion()
    {
        var (metric, service) = Stored();
        var handler = new UpdateMetricHandler(service.Object, CurrentUser);
        var payload = Payload();
        payload.Name = "Renamed";

        var vm = await handler.Handle(new UpdateMetric(metric.Id, payload), CancellationToken.None);

        Assert.Equal("Renamed", vm.Name);
        Assert.Equal(1, vm.CurrentVersion.Version);
        service.Verify(x => x.TryAddVersionAsync(It.IsAny<MetricVersion>()), Times.Never);
        service.Verify(x => x.UpdateAsync(metric), Times.Once);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)] // another update added version 2 first
    public async Task Update_WithANewResult_AddsTheNextVersionFirst(bool added)
    {
        var (metric, service) = Stored();
        service.Setup(x => x.TryAddVersionAsync(It.IsAny<MetricVersion>())).ReturnsAsync(added);
        var handler = new UpdateMetricHandler(service.Object, CurrentUser);

        var handle = handler.Handle(new UpdateMetric(metric.Id, Payload("Error percentage in 1 minute")), CancellationToken.None).AsTask();

        if (added)
        {
            var vm = await handle;
            Assert.Equal(2, vm.CurrentVersion.Version);
            Assert.Equal(2, vm.Versions.Count);
        }
        else
        {
            await Assert.ThrowsAsync<ConflictException>(() => handle);
        }

        service.Verify(x => x.TryAddVersionAsync(It.Is<MetricVersion>(v => v.Version == 2)), Times.Once);
        service.Verify(x => x.UpdateAsync(metric), added ? Times.Once : Times.Never);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Delete_RemovesTheMetricWithItsVersions_UnlessABindingUsesIt(bool used)
    {
        var (metric, service) = Stored();
        var bindings = new Mock<ISourceBindingService>();
        bindings.Setup(x => x.AnyAsync(It.IsAny<System.Linq.Expressions.Expression<Func<SourceBinding, bool>>>()))
            .ReturnsAsync(used);
        var handler = new DeleteMetricHandler(service.Object, bindings.Object);

        var handle = handler.Handle(new DeleteMetric { Id = metric.Id }, CancellationToken.None).AsTask();

        if (used)
        {
            var ex = await Assert.ThrowsAsync<BusinessException>(() => handle);
            Assert.Equal(ErrorCodes.MetricIsBeingUsed, ex.Message);
        }
        else
        {
            Assert.True(await handle);
        }

        service.Verify(x => x.DeleteWithVersionsAsync(metric.Id), used ? Times.Never : Times.Once);
    }
}
