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
    [InlineData("")]
    [InlineData("Checkout")]
    [InlineData("1_checkout")]
    [InlineData("checkout-error")]
    public void InvalidKey_HasError(string key)
    {
        var request = Request();
        request.Key = key;

        var result = new CreateMetricValidator().Validate(request);

        Assert.Contains(result.Errors, x => x.ErrorCode is "key_is_required" or "key_is_invalid");
    }

    [Fact]
    public void ResultSemanticsRepeatingTheName_HasInvalidError()
    {
        var request = Request();
        request.ResultSemantics = " checkout error rate ";

        var result = new CreateMetricValidator().Validate(request);

        Assert.Contains(result.Errors, x => x.ErrorCode == ErrorCodes.Invalid("resultSemantics"));
    }

    [Fact]
    public void UnsupportedUnit_HasInvalidError()
    {
        var request = Request();
        request.ResultContract.MeasurementKind = MeasurementKinds.Count;

        var result = new CreateMetricValidator().Validate(request);

        Assert.Contains(result.Errors, x => x.ErrorCode == ErrorCodes.Invalid("unit"));
    }

    [Fact]
    public void ConstraintOutsideTheUnitRange_HasInvalidError()
    {
        var request = Request();
        request.ResultContract.Constraints = new MetricConstraints { Maximum = 101 };

        var result = new CreateMetricValidator().Validate(request);

        Assert.Contains(result.Errors, x => x.ErrorCode == ErrorCodes.Invalid("constraints"));
    }

    [Fact]
    public void MissingContract_HasRequiredError()
    {
        var request = Request();
        request.ResultContract = null;

        var result = new CreateMetricValidator().Validate(request);

        Assert.Contains(result.Errors, x => x.ErrorCode == ErrorCodes.Required("resultContract"));
    }
}
