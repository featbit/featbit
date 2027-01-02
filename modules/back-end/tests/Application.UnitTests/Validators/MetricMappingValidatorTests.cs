using Application.Bases;
using Application.ReleaseHealth;
using Domain.ReleaseHealth;

namespace Application.UnitTests.Validators;

public class MetricMappingValidatorTests
{
    private static readonly Guid WorkspaceId = Guid.NewGuid();
    private static readonly Guid OrgId = Guid.NewGuid();

    private static GuardRule Rule(string severity = RuleSeverities.Warning) => new()
    {
        Name = "Error rate too high",
        Severity = severity,
        Operator = RuleOperators.GreaterThan,
        Threshold = 5,
        Reducer = RuleReducers.Latest,
        LookbackMinutes = 5,
        WebhookId = Guid.NewGuid()
    };

    private static CreateMetricMapping Create(List<GuardRule> rules) => new(
        WorkspaceId, OrgId, Guid.NewGuid(), "checkout",
        new CreateMetricMappingPayload { MetricId = Guid.NewGuid(), Rules = rules });

    private static UpdateGuardRules Update(List<GuardRule> rules) => new(
        WorkspaceId, OrgId, Guid.NewGuid(), "checkout", Guid.NewGuid(),
        new UpdateGuardRulesPayload { Rules = rules });

    [Fact]
    public void ValidOrEmptyRules_IsValid()
    {
        Assert.True(new CreateMetricMappingValidator().Validate(Create([Rule()])).IsValid);
        Assert.True(new UpdateGuardRulesValidator().Validate(Update([Rule()])).IsValid);
        Assert.True(new UpdateGuardRulesValidator().Validate(Update([])).IsValid);
    }

    [Fact]
    public void MissingRules_IsOnlyValidOnCreate()
    {
        var update = new UpdateGuardRulesValidator().Validate(Update(null!));

        Assert.True(new CreateMetricMappingValidator().Validate(Create(null!)).IsValid);
        Assert.Equal(ErrorCodes.Required("rules"), Assert.Single(update.Errors).ErrorCode);
    }

    [Fact]
    public void OneInvalidOrNullRule_HasInvalidError()
    {
        foreach (var rules in new List<GuardRule>[] { [Rule(), Rule("info")], [Rule(), null!] })
        {
            var create = new CreateMetricMappingValidator().Validate(Create(rules));
            var update = new UpdateGuardRulesValidator().Validate(Update(rules));

            Assert.Equal(ErrorCodes.Invalid("rules"), Assert.Single(create.Errors).ErrorCode);
            Assert.Equal(ErrorCodes.Invalid("rules"), Assert.Single(update.Errors).ErrorCode);
        }
    }
}
