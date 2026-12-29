using Domain.ReleaseHealth;

namespace Domain.UnitTests.ReleaseHealth;

public class GuardRuleTests
{
    private static GuardRule Rule(Action<GuardRule>? change = null)
    {
        var rule = new GuardRule
        {
            Name = "Error rate too high",
            Severity = RuleSeverities.Critical,
            Operator = RuleOperators.GreaterThan,
            Threshold = 5,
            Reducer = RuleReducers.Average,
            LookbackMinutes = 5,
            WebhookId = Guid.NewGuid()
        };
        change?.Invoke(rule);

        return rule;
    }

    [Fact]
    public void ValuesWithinTheLimits_IsValid()
    {
        Assert.True(Rule().IsValid());
        Assert.True(Rule(x => x.Threshold = 0).IsValid());
        Assert.True(Rule(x =>
        {
            x.Name = new string('a', 80);
            x.LookbackMinutes = x.SustainMinutes = x.RecoveryMinutes = x.DataDelayMinutes = 60;
        }).IsValid());
    }

    [Fact]
    public void MissingOrUnknownValue_IsInvalid()
    {
        Assert.False(Rule(x => x.Name = " ").IsValid());
        Assert.False(Rule(x => x.Name = new string('a', 81)).IsValid());
        Assert.False(Rule(x => x.Severity = "info").IsValid());
        Assert.False(Rule(x => x.Operator = "==").IsValid());
        Assert.False(Rule(x => x.Threshold = null).IsValid());
        Assert.False(Rule(x => x.Threshold = double.PositiveInfinity).IsValid());
        Assert.False(Rule(x => x.Reducer = "sum").IsValid());
        Assert.False(Rule(x => x.WebhookId = Guid.Empty).IsValid());
    }

    [Theory]
    [InlineData(0, 0, 0, 0)]
    [InlineData(61, 0, 0, 0)]
    [InlineData(5, -1, 0, 0)]
    [InlineData(5, 61, 0, 0)]
    [InlineData(5, 0, -1, 0)]
    [InlineData(5, 0, 61, 0)]
    [InlineData(5, 0, 0, -1)]
    [InlineData(5, 0, 0, 61)]
    public void MinutesOutsideTheLimits_IsInvalid(int lookback, int sustain, int recovery, int dataDelay)
    {
        var rule = Rule(x =>
        {
            x.LookbackMinutes = lookback;
            x.SustainMinutes = sustain;
            x.RecoveryMinutes = recovery;
            x.DataDelayMinutes = dataDelay;
        });

        Assert.False(rule.IsValid());
    }
}
