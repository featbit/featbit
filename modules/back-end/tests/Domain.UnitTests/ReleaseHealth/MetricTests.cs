using Domain.ReleaseHealth;

namespace Domain.UnitTests.ReleaseHealth;

public class MetricTests
{
    private static MetricResultContract Contract(
        string measurementKind,
        string unitKind,
        double? minimum = null,
        double? maximum = null,
        string numerator = null,
        string per = null) => new()
    {
        MeasurementKind = measurementKind,
        Unit = new MetricUnit { Kind = unitKind, Numerator = numerator, Per = per },
        Constraints = new MetricConstraints { Minimum = minimum, Maximum = maximum }
    };

    [Theory]
    [InlineData("gauge", "count", true)]
    [InlineData("gauge", "percent", true)]
    [InlineData("gauge", "ratio", true)]
    [InlineData("gauge", "duration", true)]
    [InlineData("gauge", "data", true)]
    [InlineData("count", "count", true)]
    [InlineData("ratio", "percent", true)]
    [InlineData("ratio", "ratio", true)]
    [InlineData("count", "percent", false)]
    [InlineData("ratio", "duration", false)]
    [InlineData("rate", "count", false)]
    [InlineData("gauge", "rate", false)]
    [InlineData("gauge", "milliseconds", false)]
    public void HasSupportedUnit_AllowsOnlyTheSupportedProfiles(string measurementKind, string unitKind, bool expected)
    {
        Assert.Equal(expected, Contract(measurementKind, unitKind).HasSupportedUnit());
    }

    [Theory]
    [InlineData("requests", "second", true)]
    [InlineData("users", "second", false)]
    [InlineData("requests", "day", false)]
    [InlineData(null, null, false)]
    public void HasSupportedUnit_RateNeedsAKnownNumeratorAndPeriod(string numerator, string per, bool expected)
    {
        var contract = Contract("rate", "rate", numerator: numerator, per: per);

        Assert.Equal(expected, contract.HasSupportedUnit());
    }

    [Fact]
    public void HasSupportedUnit_OnlyRateTakesANumerator()
    {
        Assert.False(Contract("ratio", "percent", numerator: "requests", per: "second").HasSupportedUnit());
    }

    [Theory]
    [InlineData("percent", 0d, 100d, true)]
    [InlineData("percent", null, 101d, false)]
    [InlineData("ratio", null, 2d, false)]
    [InlineData("ratio", 0.5d, 0.2d, false)] // minimum above maximum
    [InlineData("count", -1d, null, false)]
    [InlineData("duration", 0d, double.PositiveInfinity, false)]
    [InlineData("duration", null, null, true)]
    public void HasValidConstraints_KeepsThemFiniteOrderedAndInTheUnitRange(
        string unitKind, double? minimum, double? maximum, bool expected)
    {
        var contract = Contract(unitKind == "count" ? "count" : "gauge", unitKind, minimum, maximum);

        Assert.Equal(expected, contract.HasValidConstraints());
    }

    [Fact]
    public void NewVersion_SetsTheFixedContractFields()
    {
        var contract = Contract("ratio", "percent");
        contract.ResultKind = "multi_series";

        var version = new MetricVersion(Guid.NewGuid(), 1, "Error percentage", contract, Guid.NewGuid());

        Assert.Equal(1, version.ResultContract.SchemaVersion);
        Assert.Equal(MetricResultContract.NumericTimeSeries, version.ResultContract.ResultKind);
        Assert.Equal(MetricResultContract.Single, version.ResultContract.Cardinality);
        Assert.Equal("zero_to_one_hundred", version.ResultContract.Unit.Scale);
        Assert.False(version.ResultContract.Constraints.AllowNaN);
        Assert.False(version.ResultContract.Constraints.AllowInfinity);
    }

    [Fact]
    public void Next_WithTheSameResult_ReturnsNull()
    {
        var version = new MetricVersion(Guid.NewGuid(), 1, "Error percentage", Contract("ratio", "percent", 0, 100), Guid.NewGuid());

        Assert.Null(version.Next("Error percentage", Contract("ratio", "percent", 0, 100), Guid.NewGuid()));
    }

    [Theory]
    [InlineData("Error percentage in 1 minute", "percent", 100d)]
    [InlineData("Error percentage", "ratio", 1d)]
    [InlineData("Error percentage", "percent", 50d)]
    public void Next_WithAChangedSemanticsOrContract_ReturnsTheNextVersion(
        string resultSemantics, string unitKind, double maximum)
    {
        var metricId = Guid.NewGuid();
        var creatorId = Guid.NewGuid();
        var version = new MetricVersion(metricId, 1, "Error percentage", Contract("ratio", "percent", 0, 100), Guid.NewGuid());

        var next = version.Next(resultSemantics, Contract("ratio", unitKind, 0, maximum), creatorId);

        Assert.Equal(metricId, next.MetricId);
        Assert.Equal(2, next.Version);
        Assert.Equal(resultSemantics, next.ResultSemantics);
        Assert.Equal(creatorId, next.CreatorId);
        Assert.Equal("Error percentage", version.ResultSemantics);
        Assert.Equal("percent", version.ResultContract.Unit.Kind);
    }
}
