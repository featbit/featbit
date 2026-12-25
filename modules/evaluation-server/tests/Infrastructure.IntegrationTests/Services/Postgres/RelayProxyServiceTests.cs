using Dapper;
using Infrastructure.IntegrationTests.Fixtures;
using Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Streaming.Services;

namespace Infrastructure.IntegrationTests.Services.Postgres;

[Collection(FeatBitPostgresCollection.Name)]
public class RelayProxyServiceTests(FeatBitPostgresFixture fixture) : RelayProxyServiceTestBase
{
    private NpgsqlDataSource? _source;

    protected override async Task<IRelayProxyService> SetupAsync()
    {
        _source = NpgsqlDataSource.Create(fixture.ConnectionString);
        await using var connection = await _source.OpenConnectionAsync();
        await connection.ExecuteAsync("""
            INSERT INTO projects (id, organization_id, name, key, created_at, updated_at)
            VALUES (@ProjectId, @Org, 'Project', 'project', now(), now());

            INSERT INTO environments (id, project_id, name, key, secrets, created_at, updated_at)
            VALUES (@EnvId, @ProjectId, 'Production', 'prod', jsonb_build_array(jsonb_build_object('type', 'server', 'value', @SecretValue)), now(), now());

            INSERT INTO relay_proxies (id, organization_id, name, key, is_all_envs, scopes, created_at, updated_at)
            VALUES (@Id, @Org, 'Proxy', @Key, false, jsonb_build_array(@EnvId), now(), now());
            """, new { Id = Guid.NewGuid(), Key = ProxyKey, ProjectId, EnvId, Org = OrganizationId, SecretValue });

        return CreateService(DbProvider.Postgres, new ServiceCollection().AddSingleton(_source));
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        if (_source != null)
        {
            await _source.DisposeAsync();
        }
    }
}
