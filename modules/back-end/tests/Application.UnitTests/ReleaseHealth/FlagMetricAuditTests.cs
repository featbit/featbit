using Application.ReleaseHealth;
using Application.Services;
using Application.Services.ReleaseHealth;
using Domain.Environments;
using Domain.FeatureFlags;
using Domain.ReleaseHealth;
using Domain.Webhooks;

namespace Application.UnitTests.ReleaseHealth;

public class FlagMetricAuditTests : AuditLogTestBase
{
    private const string Keyword = "Checkout checkout Error rate error_rate";

    private readonly FeatureFlag _flag =
        new() { Id = Guid.NewGuid(), EnvId = EnvId, Key = "checkout", Name = "Checkout" };
    private readonly Mock<IFeatureFlagService> _flags = new();
    private readonly Mock<IEnvironmentService> _environments = new();
    private readonly Mock<IFlagMetricMappingService> _mappings = new();
    private readonly FlagMetricMapping _mapping;
    private readonly Webhook _webhook;
    private readonly List<Webhook> _storedWebhooks;

    public FlagMetricAuditTests()
    {
        _webhook = new Webhook(
            OrgId, "On-call", [], $"https://{Secret}", [], [new("Authorization", Secret)], "", "", Secret,
            isActive: true, preventEmptyPayloads: true, Guid.NewGuid())
        {
            Id = Guid.NewGuid()
        };
        _storedWebhooks = [_webhook];
        _mapping = new FlagMetricMapping(EnvId, _flag.Id, Metric.Id, [Rule(threshold: 5)]) { Id = Guid.NewGuid() };

        var env = new ResourceDescriptor
        {
            Organization = new IdNameKeyProps { Id = OrgId },
            Project = new IdNameKeyProps { Id = ProjectId }
        };
        _environments.Setup(x => x.GetResourceDescriptorAsync(EnvId)).ReturnsAsync(env);
        _flags.Setup(x => x.GetAsync(EnvId, "checkout")).ReturnsAsync(_flag);
        Metrics.Setup(x => x.GetAsync(Metric.Id)).ReturnsAsync(Metric);
        _mappings.Setup(x => x.GetAsync(_mapping.Id)).ReturnsAsync(_mapping);
        _mappings.Setup(x => x.AddOneAsync(It.IsAny<FlagMetricMapping>()))
            .Callback((FlagMetricMapping mapping) => mapping.Id = CreatedId);
        _mappings.Setup(x => x.GetAuditSnapshotAsync(It.IsAny<FlagMetricMapping>(), _flag))
            .ReturnsAsync((FlagMetricMapping mapping, FeatureFlag flag) => new MappingAuditSnapshot(
                mapping, flag, StoredMetrics.Find(x => x.Id == mapping.MetricId), _storedWebhooks));
    }

    [Fact]
    public async Task Create_RecordsTheNewMetricOfTheFlag()
    {
        var rule = Rule(threshold: 5);

        await CreateAsync(new CreateMetricMappingPayload { MetricId = Metric.Id, Rules = [rule] });

        AssertLog(
            "FlagReleaseMetric", "Create", CreatedId, EnvId, Keyword,
            before: "",
            after: MappingJson(CreatedId, RuleJson(rule.Id, threshold: 5)));
    }

    [Fact]
    public async Task Create_WithoutRules_RecordsAnEmptyList()
    {
        await CreateAsync(new CreateMetricMappingPayload { MetricId = Metric.Id });

        AssertLog(
            "FlagReleaseMetric", "Create", CreatedId, EnvId, Keyword,
            before: "",
            after: MappingJson(CreatedId));
    }

    [Fact]
    public async Task UpdateRules_RecordsTheRulesBeforeAndAfter()
    {
        var ruleId = _mapping.Rules[0].Id;
        var newRule = Rule(threshold: 7);

        await UpdateRulesAsync(Rule(threshold: 6, ruleId), newRule);

        AssertLog(
            "FlagReleaseMetric", "Update", _mapping.Id, EnvId, Keyword,
            before: MappingJson(_mapping.Id, RuleJson(ruleId, threshold: 5)),
            after: MappingJson(_mapping.Id, RuleJson(ruleId, threshold: 6), RuleJson(newRule.Id, threshold: 7)));
    }

    [Fact]
    public async Task UpdateRules_WithTheSameRules_RecordsNothing()
    {
        await UpdateRulesAsync(Rule(threshold: 5, _mapping.Rules[0].Id));

        Assert.Empty(Logs);
    }

    [Fact]
    public async Task UpdateRules_WhenTheSaveFails_RecordsNothing()
    {
        _mappings.Setup(x => x.UpdateAsync(_mapping)).ThrowsAsync(new TimeoutException());

        await Assert.ThrowsAsync<TimeoutException>(() => UpdateRulesAsync(Rule(threshold: 6)));

        Assert.Empty(Logs);
    }

    [Fact]
    public async Task Delete_RecordsTheRemovedMetricOfTheFlag()
    {
        await DeleteAsync();

        AssertLog(
            "FlagReleaseMetric", "Remove", _mapping.Id, EnvId, Keyword,
            before: MappingJson(_mapping.Id, RuleJson(_mapping.Rules[0].Id, threshold: 5)),
            after: "");
    }

    [Fact]
    public async Task Delete_WhenTheSaveFails_RecordsNothing()
    {
        _mappings.Setup(x => x.DeleteOneAsync(_mapping.Id)).ThrowsAsync(new TimeoutException());

        await Assert.ThrowsAsync<TimeoutException>(DeleteAsync);

        Assert.Empty(Logs);
    }

    [Fact]
    public async Task DeletedMetricAndWebhook_KeepTheirIdsWithoutNames()
    {
        StoredMetrics.Remove(Metric);
        _storedWebhooks.Remove(_webhook);

        await DeleteAsync();

        var expected = MappingJson(_mapping.Id, RuleJson(_mapping.Rules[0].Id, threshold: 5))
            .Replace("error_rate", "")
            .Replace("Error rate", "")
            .Replace("On-call", "");
        AssertJson(expected, Assert.Single(Logs).DataChange.Previous);
    }

    private async Task CreateAsync(CreateMetricMappingPayload payload)
    {
        var handler = new CreateMetricMappingHandler(
            _flags.Object,
            _environments.Object,
            Metrics.Object,
            Mock.Of<IWebhookService>(),
            _mappings.Object,
            User,
            Publisher.Object);

        await handler.Handle(new CreateMetricMapping(WorkspaceId, OrgId, EnvId, "checkout", payload), Token);
    }

    private async Task UpdateRulesAsync(params GuardRule[] rules)
    {
        var handler = new UpdateGuardRulesHandler(
            _flags.Object, _environments.Object, Mock.Of<IWebhookService>(), _mappings.Object, User, Publisher.Object);
        var payload = new UpdateGuardRulesPayload { Rules = [..rules] };

        await handler.Handle(
            new UpdateGuardRules(WorkspaceId, OrgId, EnvId, "checkout", _mapping.Id, payload), Token);
    }

    private async Task DeleteAsync()
    {
        var request = new DeleteMetricMapping
        {
            WorkspaceId = WorkspaceId,
            OrgId = OrgId,
            EnvId = EnvId,
            Key = "checkout",
            Id = _mapping.Id
        };

        await new DeleteMetricMappingHandler(_flags.Object, _mappings.Object, User, Publisher.Object)
            .Handle(request, Token);
    }

    // Every number is different, so the record cannot mix them up. A rule without an ID gets one when it is saved.
    private GuardRule Rule(double threshold, Guid id = default) => new()
    {
        Id = id,
        Name = "Too many errors",
        Severity = RuleSeverities.Warning,
        Operator = RuleOperators.GreaterThan,
        Threshold = threshold,
        Reducer = RuleReducers.Average,
        LookbackMinutes = 10,
        SustainMinutes = 11,
        RecoveryMinutes = 12,
        DataDelayMinutes = 13,
        WebhookId = _webhook.Id
    };

    private string MappingJson(Guid id, params string[] rules) => $$"""
        {
          "flag": { "key": "checkout", "id": "{{_flag.Id}}", "name": "Checkout" },
          "metric": { "key": "error_rate", "id": "{{Metric.Id}}", "name": "Error rate" },
          "rules": [{{string.Join(", ", rules)}}],
          "id": "{{id}}",
          "name": "Checkout",
          "key": "checkout"
        }
        """;

    private string RuleJson(Guid id, int threshold) => $$"""
        {
          "id": "{{id}}",
          "name": "Too many errors",
          "severity": "warning",
          "operator": ">",
          "threshold": {{threshold}},
          "reducer": "average",
          "lookbackMinutes": 10,
          "sustainMinutes": 11,
          "recoveryMinutes": 12,
          "dataDelayMinutes": 13,
          "webhook": { "id": "{{_webhook.Id}}", "name": "On-call" }
        }
        """;
}
