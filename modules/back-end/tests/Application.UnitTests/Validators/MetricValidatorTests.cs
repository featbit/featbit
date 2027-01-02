using Application.Bases;
using Application.ReleaseHealth;
using Domain.ReleaseHealth;

namespace Application.UnitTests.Validators;

public class MetricValidatorTests
{
    private static readonly Guid WorkspaceId = Guid.NewGuid();
    private static readonly Guid OrgId = Guid.NewGuid();

    private static CreateMetric Request() => new(WorkspaceId, OrgId, Guid.NewGuid(), new CreateMetricPayload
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
        var updateRequest = new UpdateMetric(WorkspaceId, OrgId, Guid.NewGuid(), Guid.NewGuid(), Request());

        var create = new CreateMetricValidator().Validate(Request());
        var update = new UpdateMetricValidator().Validate(updateRequest);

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

    [Theory]
    [InlineData(0, 10, true)]
    [InlineData(-1, 10, false)]
    [InlineData(0, 0, false)]
    [InlineData(0, 100, true)]
    [InlineData(0, 101, false)]
    [InlineData(int.MaxValue, 1, true)]
    [InlineData(429496730, 10, false)]
    public void MetricsAndBindingHistory_ValidatePaging(int pageIndex, int pageSize, bool expected)
    {
        var filter = new MetricFilter { PageIndex = pageIndex, PageSize = pageSize };
        var metrics = new GetMetrics { ProjectId = Guid.NewGuid(), Filter = filter };
        var history = new GetBindingHistory
        {
            EnvId = Guid.NewGuid(),
            MetricId = Guid.NewGuid(),
            Filter = filter
        };

        Assert.Equal(expected, new GetMetricsValidator().Validate(metrics).IsValid);
        Assert.Equal(expected, new GetBindingHistoryValidator().Validate(history).IsValid);
    }
}
