using System.Text.Json;
using Application.Bases.Exceptions;
using Application.ReleaseHealth;
using Application.Services.ReleaseHealth;
using Domain.ReleaseHealth;

namespace Application.UnitTests.ReleaseHealth;

public class MetricSourceAuditTests : AuditLogTestBase
{
    private readonly Mock<IMetricSourceService> _sources = new();
    private readonly ICredentialProtector _protector = Mock.Of<ICredentialProtector>(x =>
        x.Protect(EnvId, It.IsAny<MetricSourceCredential>()) == $"new {Secret}");
    private readonly MetricSource _source;

    public MetricSourceAuditTests()
    {
        _source = new MetricSource(
            EnvId, "Prom", MetricSourceProviderTypes.PrometheusCompatible, Settings("https://a"), $"old {Secret}")
        {
            Id = Guid.NewGuid()
        };
        _sources.Setup(x => x.GetAsync(EnvId, _source.Id)).ReturnsAsync(_source);
        _sources.Setup(x => x.UpdateKeepingCredentialAsync(_source)).ReturnsAsync(true);
        _sources.Setup(x => x.AddOneAsync(It.IsAny<MetricSource>()))
            .Callback((MetricSource source) => source.Id = CreatedId);
    }

    [Fact]
    public async Task Create_RecordsTheNewSourceWithoutItsCredential()
    {
        var handler = new CreateMetricSourceHandler(_sources.Object, _protector, User, Publisher.Object);
        var payload = Payload("Prom", "https://a", Secret);

        await handler.Handle(new CreateMetricSource(WorkspaceId, OrgId, EnvId, payload), Token);

        AssertLog(
            "ReleaseMetricSource", "Create", CreatedId, EnvId, "Prom",
            before: "",
            after: SourceJson(CreatedId, "Prom", "https://a", hasCredential: true));
    }

    [Fact]
    public async Task Update_RecordsTheSourceBeforeAndAfter()
    {
        await UpdateAsync(Payload("Backup", "https://a"));

        AssertLog(
            "ReleaseMetricSource", "Update", _source.Id, EnvId, "Backup",
            before: SourceJson(_source.Id, "Prom", "https://a", hasCredential: true),
            after: SourceJson(_source.Id, "Backup", "https://a", hasCredential: true));
    }

    [Fact]
    public async Task Update_WithANewCredential_RecordsOnlyWhenItChanged()
    {
        await UpdateAsync(Payload("Prom", "https://a", Secret));

        AssertLog(
            "ReleaseMetricSource", "Update", _source.Id, EnvId, "Prom",
            before: SourceJson(_source.Id, "Prom", "https://a", hasCredential: true),
            after: SourceJson(_source.Id, "Prom", "https://a", hasCredential: true, _source.UpdatedAt));
    }

    [Fact]
    public async Task Update_WithANewEndpoint_RecordsThatTheCredentialWasCleared()
    {
        await UpdateAsync(Payload("Prom", "https://b"));

        AssertLog(
            "ReleaseMetricSource", "Update", _source.Id, EnvId, "Prom",
            before: SourceJson(_source.Id, "Prom", "https://a", hasCredential: true),
            after: SourceJson(_source.Id, "Prom", "https://b", hasCredential: false, _source.UpdatedAt));
    }

    [Fact]
    public async Task Update_WithNoCredentialToClear_RecordsNoCredentialChange()
    {
        _source.Credential = null;

        await UpdateAsync(Payload("Prom", "https://b"));

        AssertLog(
            "ReleaseMetricSource", "Update", _source.Id, EnvId, "Prom",
            before: SourceJson(_source.Id, "Prom", "https://a", hasCredential: false),
            after: SourceJson(_source.Id, "Prom", "https://b", hasCredential: false));
    }

    [Fact]
    public async Task Update_WithTheSameValues_RecordsNothing()
    {
        await UpdateAsync(Payload("Prom", "https://a"));

        Assert.Empty(Logs);
    }

    [Fact]
    public async Task Update_WithAConflict_RecordsNothing()
    {
        _sources.Setup(x => x.UpdateKeepingCredentialAsync(_source)).ReturnsAsync(false);

        await Assert.ThrowsAsync<ConflictException>(() => UpdateAsync(Payload("Backup", "https://a")));

        Assert.Empty(Logs);
    }

    [Fact]
    public async Task Delete_RecordsTheRemovedSource()
    {
        await DeleteAsync();

        AssertLog(
            "ReleaseMetricSource", "Remove", _source.Id, EnvId, "Prom",
            before: SourceJson(_source.Id, "Prom", "https://a", hasCredential: true),
            after: "");
    }

    [Fact]
    public async Task Delete_WhenTheSaveFails_RecordsNothing()
    {
        _sources.Setup(x => x.DeleteOneAsync(_source.Id)).ThrowsAsync(new TimeoutException());

        await Assert.ThrowsAsync<TimeoutException>(DeleteAsync);

        Assert.Empty(Logs);
    }

    private async Task UpdateAsync(MetricSourcePayload payload) =>
        await new UpdateMetricSourceHandler(_sources.Object, _protector, User, Publisher.Object)
            .Handle(new UpdateMetricSource(WorkspaceId, OrgId, EnvId, _source.Id, payload), Token);

    private async Task DeleteAsync() =>
        await new DeleteMetricSourceHandler(_sources.Object, User, Publisher.Object).Handle(
            new DeleteMetricSource { WorkspaceId = WorkspaceId, OrgId = OrgId, EnvId = EnvId, Id = _source.Id }, Token);

    private static MetricSourcePayload Payload(string name, string endpoint, string? token = null) => new()
    {
        Name = name,
        ProviderType = MetricSourceProviderTypes.PrometheusCompatible,
        Settings = Settings(endpoint),
        Credential = token == null
            ? null
            : new MetricSourceCredential { Prometheus = new PrometheusCredential { Token = token } }
    };

    private static MetricSourceSettings Settings(string endpoint) => new()
    {
        Prometheus = new PrometheusSettings
        {
            Endpoint = endpoint,
            Authentication = new PrometheusAuthentication { Type = PrometheusAuthenticationTypes.BearerToken }
        }
    };

    private static string SourceJson(
        Guid id, string name, string endpoint, bool hasCredential, DateTime? credentialChangedAt = null)
    {
        var changedAt = credentialChangedAt == null
            ? ""
            : $"\"credentialChangedAt\": {JsonSerializer.Serialize(credentialChangedAt)},";

        return $$"""
            {
              "providerType": "prometheus-compatible",
              "settings": {
                "prometheus": {
                  "endpoint": "{{endpoint}}",
                  "authentication": { "type": "bearer_token", "username": null }
                },
                "azureMonitor": null
              },
              "hasCredential": {{JsonSerializer.Serialize(hasCredential)}},
              {{changedAt}}
              "id": "{{id}}",
              "name": "{{name}}"
            }
            """;
    }
}
