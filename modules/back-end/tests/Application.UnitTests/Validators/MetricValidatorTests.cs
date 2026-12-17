using Application.Bases;
using Application.ReleaseHealth;
using Domain.ReleaseHealth;

namespace Application.UnitTests.Validators;

public class MetricValidatorTests
{
    private static CreateMetric Request() => new(Guid.NewGuid(), new CreateMetricPayload
    {
        Key = "checkout_error_rate",
        Name = "Checkout error rate",
        Category = MetricCategories.Reliability,
        ResultSemantics = "The percentage of checkout requests that failed in the last 5 minutes.",
        ResultContract = new MetricResultContract
        {
            MeasurementKind = MeasurementKinds.Ratio,
            Unit = new MetricUnit { Kind = MetricUnitKinds.Percent }
        }
    });

    [Fact]
    public void ValidRequest_IsValid()
    {
        var create = new CreateMetricValidator().Validate(Request());
        var update = new UpdateMetricValidator().Validate(new UpdateMetric(Guid.NewGuid(), Request()));

        Assert.True(create.IsValid);
        Assert.True(update.IsValid);
    }

    [Theory]
    [InlineData("Checkout")]
    [InlineData("checkout-error")]
    [InlineData("checkout_error_rate\n")]
    public void InvalidKey_HasError(string key)
    {
        var request = Request();
        request.Key = key;

        var result = new CreateMetricValidator().Validate(request);

        Assert.Contains(result.Errors, x => x.ErrorCode == ErrorCodes.Invalid("key"));
    }

    [Fact]
    public void ResultSemanticsRepeatingTheName_HasInvalidError()
    {
        var request = Request();
        request.ResultSemantics = " checkout error rate ";

        var result = new CreateMetricValidator().Validate(request);

        Assert.Contains(result.Errors, x => x.ErrorCode == ErrorCodes.Invalid("resultSemantics"));
    }
}
