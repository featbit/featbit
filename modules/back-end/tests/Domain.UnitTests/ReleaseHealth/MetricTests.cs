using Domain.ReleaseHealth;

namespace Domain.UnitTests.ReleaseHealth;

public class MetricTests
{
    private static MetricResultContract Contract(
        string measurementKind,
        string unitKind,
        double? minimum = null,
        double? maximum = null,
        string? numerator = null,
        string? per = null) => new()
    {
        MeasurementKind = measurementKind,
        Unit = new MetricUnit { Kind = unitKind, Numerator = numerator, Per = per },
        Constraints = new MetricConstraints { Minimum = minimum, Maximum = maximum }
    };

    [Theory]
    [InlineData("gauge", "duration", true)]
    [InlineData("ratio", "percent", true)]
    [InlineData("count", "percent", false)]
    [InlineData("rate", "count", false)]
    public void HasSupportedUnit_AllowsOnlyTheSupportedProfiles(string measurementKind, string unitKind, bool expected)
    {
        Assert.Equal(expected, Contract(measurementKind, unitKind).HasSupportedUnit());
    }

    [Theory]
    [InlineData("requests", "second", true)]
    [InlineData("users", "second", false)]
    [InlineData(null, null, false)]
    public void HasSupportedUnit_RateNeedsAKnownNumeratorAndPeriod(string? numerator, string? per, bool expected)
    {
        var contract = Contract("rate", "rate", numerator: numerator, per: per);

        Assert.Equal(expected, contract.HasSupportedUnit());
    }

    [Theory]
    [InlineData("percent", 0d, 100d, true)]
    [InlineData("percent", null, 101d, false)]
    [InlineData("ratio", 0.5d, 0.2d, false)] // minimum above maximum
    [InlineData("duration", 0d, double.PositiveInfinity, false)]
    public void HasValidConstraints_KeepsThemFiniteOrderedAndInTheUnitRange(
        string unitKind, double? minimum, double? maximum, bool expected)
    {
        var contract = Contract(unitKind == "count" ? "count" : "gauge", unitKind, minimum, maximum);

        Assert.Equal(expected, contract.HasValidConstraints());
    }

    [Theory]
    [InlineData(null, null, 100d, true)]
    [InlineData(null, null, 100.5d, false)] // above the unit's own range
    [InlineData(1d, 5d, 5d, true)]
    [InlineData(1d, 5d, 0.5d, false)]
    [InlineData(null, null, double.NaN, false)]
    public void Accepts_FiniteValuesWithinTheConstraintsAndTheUnitRange(
        double? minimum, double? maximum, double value, bool expected)
    {
        Assert.Equal(expected, Contract("ratio", "percent", minimum, maximum).Accepts(value));
    }

    [Fact]
    public void NewVersion_SetsTheFixedContractFields()
    {
        var contract = Contract("ratio", "percent");
        contract.ResultKind = "multi_series";

        var version = new MetricVersion(1, "Error percentage", contract, Guid.NewGuid());

        Assert.Equal(1, version.ResultContract.SchemaVersion);
        Assert.Equal(MetricResultContract.NumericTimeSeries, version.ResultContract.ResultKind);
        Assert.Equal(MetricResultContract.Single, version.ResultContract.Cardinality);
        Assert.Equal("zero_to_one_hundred", version.ResultContract.Unit.Scale);
        Assert.False(version.ResultContract.Constraints.AllowNaN);
        Assert.False(version.ResultContract.Constraints.AllowInfinity);
    }

    private static Metric NewMetric() => new(
        Guid.NewGuid(), "checkout_error_rate", "Checkout error rate", null, null, 2, "Error percentage",
        Contract("ratio", "percent", 0, 100), Guid.NewGuid()
    );

    [Fact]
    public void Update_WithTheSameResult_KeepsTheVersion()
    {
        var metric = NewMetric();
        var current = metric.CurrentVersionId;

        metric.Update("Checkout errors", "Renamed", "quality", 3, "Error percentage", Contract("ratio", "percent", 0, 100), Guid.NewGuid());

        Assert.Single(metric.Versions);
        Assert.Equal("Checkout errors", metric.Name);
        Assert.Equal(current, metric.CurrentVersionId);
    }

    [Theory]
    [InlineData("Error percentage in 1 minute", "percent", 100d)]
    [InlineData("Error percentage", "percent", 50d)]
    public void Update_WithAChangedSemanticsOrContract_AddsTheNextVersion(
        string resultSemantics, string unitKind, double maximum)
    {
        var metric = NewMetric();
        var first = metric.GetCurrentVersion();
        var creatorId = Guid.NewGuid();

        metric.Update("Checkout error rate", null, null, 2, resultSemantics, Contract("ratio", unitKind, 0, maximum), creatorId);

        var next = metric.GetCurrentVersion();
        Assert.Equal(2, metric.Versions.Count);
        Assert.Equal(2, next.Version);
        Assert.NotEqual(first.Id, next.Id);
        Assert.Equal(resultSemantics, next.ResultSemantics);
        Assert.Equal(creatorId, next.CreatorId);
        Assert.Equal("Error percentage", first.ResultSemantics);
        Assert.Equal(100, first.ResultContract.Constraints.Maximum);
    }

    [Fact]
    public void GetVersionInUse_IsTheLatestVersionWithABinding()
    {
        var metric = NewMetric();
        var first = metric.GetCurrentVersion();
        metric.Update("Checkout error rate", null, null, 2, "Changed", Contract("ratio", "percent", 0, 100), Guid.NewGuid());
        var second = metric.GetCurrentVersion();

        Assert.Same(first, metric.GetVersionInUse([first.Id]));
        Assert.Same(second, metric.GetVersionInUse([second.Id, first.Id]));
        Assert.Null(metric.GetVersionInUse([]));
    }
}
