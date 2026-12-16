using Application.Bases;
using Application.Bases.Exceptions;
using Application.ReleaseHealth;
using Application.Services.ReleaseHealth;
using Domain.ReleaseHealth;

namespace Application.UnitTests.ReleaseHealth;

public class MetricHandlerTests
{
    [Fact]
    public async Task Create_WithAUsedKey_ThrowsKeyHasBeenUsed()
    {
        var service = new Mock<IMetricService>();
        service.Setup(x => x.AnyAsync(It.IsAny<System.Linq.Expressions.Expression<Func<Metric, bool>>>()))
            .ReturnsAsync(true);
        var handler = new CreateMetricHandler(service.Object);
        var payload = new CreateMetricPayload { Key = "checkout_error_rate", Name = "Checkout error rate" };

        var ex = await Assert.ThrowsAsync<BusinessException>(async () =>
            await handler.Handle(new CreateMetric(Guid.NewGuid(), payload), CancellationToken.None));

        Assert.Equal(ErrorCodes.KeyHasBeenUsed, ex.Message);
        service.Verify(x => x.AddOneAsync(It.IsAny<Metric>()), Times.Never);
    }
}
