using Domain.ReleaseHealth;

namespace Domain.UnitTests.ReleaseHealth;

public class GuardRuleCheckTests
{
    private static readonly DateTime LongAgo = At("00:00:00");

    // one point a minute from 10:00 to 10:10, with the values 0 to 10
    private readonly List<MetricPoint> _points =
        Enumerable.Range(0, 11).Select(x => new MetricPoint(At("10:00:00").AddMinutes(x), x)).ToList();

    private static DateTime At(string time) => DateTime.Parse($"2026-12-28T{time}Z").ToUniversalTime();

    private static GuardRule Rule(
        string reducer = RuleReducers.Average, string @operator = RuleOperators.GreaterThan, double threshold = 5,
        int dataDelay = 0) => new()
    {
        Id = Guid.NewGuid(),
        Reducer = reducer,
        Operator = @operator,
        Threshold = threshold,
        LookbackMinutes = 5,
        DataDelayMinutes = dataDelay
    };

    private RuleResult Check(
        GuardRule rule, string queriedAt = "10:10:07", DateTime? resumedAt = null, double? maximum = null)
    {
        var contract = new MetricResultContract
        {
            MeasurementKind = MeasurementKinds.Gauge,
            Unit = new MetricUnit { Kind = MetricUnitKinds.Count },
            Constraints = new MetricConstraints { Maximum = maximum }
        };

        return rule.Check(_points, At(queriedAt), contract, resumedAt ?? LongAgo);
    }

    private static void AssertNotChecked(string reason, RuleResult result)
    {
        Assert.Equal(reason, result.Reason);
        Assert.Null(result.Value);
        Assert.Null(result.IsBreached);
    }

    [Theory]
    [InlineData(RuleReducers.Latest, 10)]
    [InlineData(RuleReducers.Average, 7.5)]
    [InlineData(RuleReducers.Minimum, 5)]
    [InlineData(RuleReducers.Maximum, 10)]
    public void Window_EndsAtTheNewestPoint_AndIncludesBothEnds(string reducer, double value)
    {
        var rule = Rule(reducer);

        var result = Check(rule);

        Assert.Equal(rule.Id, result.RuleId);
        Assert.Null(result.Reason);
        Assert.Equal(value, result.Value);
        Assert.Equal(At("10:05:00"), result.WindowStart);
        Assert.Equal(At("10:10:00"), result.WindowEnd);
        Assert.Equal(6, result.PointCount);
    }

    [Theory]
    [InlineData(RuleOperators.GreaterThan, false, true)]
    [InlineData(RuleOperators.GreaterThanOrEqual, true, true)]
    [InlineData(RuleOperators.LessThan, false, false)]
    [InlineData(RuleOperators.LessThanOrEqual, true, false)]
    public void Operator_ComparesTheValueWithTheThreshold(string @operator, bool whenEqual, bool whenAbove)
    {
        Assert.Equal(whenEqual, Check(Rule(RuleReducers.Latest, @operator, 10)).IsBreached);
        Assert.Equal(whenAbove, Check(Rule(RuleReducers.Latest, @operator, 9)).IsBreached);
    }

    [Fact]
    public void DataDelay_IgnoresPointsThatAreTooNew()
    {
        // 10:08 is 1 minute and 59 seconds old
        var result = Check(Rule(RuleReducers.Latest, dataDelay: 2), "10:09:59");

        Assert.Equal(At("10:07:00"), result.WindowEnd);
        Assert.Equal(7, result.Value);
    }

    [Fact]
    public void NoPointWithinTheLookback_IsNoData()
    {
        Assert.Equal(10, Check(Rule(RuleReducers.Latest), "10:15:00").Value);
        AssertNotChecked(CheckReasons.NoData, Check(Rule(), "10:15:01"));

        _points.Clear();
        AssertNotChecked(CheckReasons.NoData, Check(Rule()));
    }

    [Fact]
    public void LessThanOneLookbackSinceTheResume_IsCollecting()
    {
        Assert.Null(Check(Rule(), resumedAt: At("10:05:00")).Reason);
        AssertNotChecked(CheckReasons.Collecting, Check(Rule(), resumedAt: At("10:05:01")));

        // also when there is no point yet
        _points.Clear();
        AssertNotChecked(CheckReasons.Collecting, Check(Rule(), resumedAt: At("10:09:00")));
    }

    [Fact]
    public void ThresholdOutsideTheContract_IsNotChecked()
    {
        Assert.Null(Check(Rule(threshold: 5), maximum: 5).Reason);
        AssertNotChecked(CheckReasons.ThresholdOutOfRange, Check(Rule(threshold: 5.1), maximum: 5));
    }

    // The rule is breached above 2. Its sustain time is 3 minutes and its recovery time is 2 minutes.
    // There is one value per minute, and the last one is at 10:10. Null means there is no data point.
    private bool HasLasted(double?[] values, string reducer = RuleReducers.Latest, int lookback = 5, string? resumedAt = null)
    {
        _points.Clear();
        _points.AddRange(values.Reverse().Index().Where(x => x.Item != null).Reverse()
            .Select(x => new MetricPoint(At("10:10:00").AddMinutes(-x.Index), x.Item!.Value)));
        var rule = Rule(reducer, threshold: 2);
        rule.LookbackMinutes = lookback;
        rule.SustainMinutes = 3;
        rule.RecoveryMinutes = 2;
        var resumed = resumedAt == null ? LongAgo : At(resumedAt);

        return rule.HasLasted(Check(rule, resumedAt: resumed), _points, resumed);
    }

    [Fact]
    public void Result_LastsAfterTheSustainOrRecoveryTime()
    {
        Assert.False(HasLasted([1, 3, 3, 3]));
        Assert.True(HasLasted([1, 3, 3, 3, 3]));
        Assert.False(HasLasted([3, 3, 1, 3]));

        Assert.False(HasLasted([3, 1, 1]));
        Assert.True(HasLasted([3, 1, 1, 1]));
    }

    [Fact]
    public void Result_IsComparedForTheWindowOfEveryPoint()
    {
        // the averages of each 2 points are 1, 1, 3, 5, 3, 3 and 4, so one low value does not end the breach
        Assert.True(HasLasted([1, 1, 5, 5, 1, 5, 3], RuleReducers.Average, lookback: 1));
    }

    [Fact]
    public void MissingDataAndTimeBeforeTheResume_DontCount()
    {
        // the points span 9 minutes, but only the 2 minutes after the gap count
        Assert.False(HasLasted([3, null, null, null, null, null, null, 3, 3, 3]));
        // a gap of 5 minutes is allowed, because it is not longer than the lookback
        Assert.True(HasLasted([3, null, null, null, null, 3]));

        // the first point is at 10:07, so its 5-minute window starts at 10:02
        Assert.True(HasLasted([3, 3, 3, 3], resumedAt: "10:02:00"));
        Assert.False(HasLasted([3, 3, 3, 3], resumedAt: "10:02:01"));
    }
}
