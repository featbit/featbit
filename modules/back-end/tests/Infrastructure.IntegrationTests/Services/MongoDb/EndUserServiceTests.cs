using Infrastructure.IntegrationTests.Fixtures;
using Infrastructure.Persistence.MongoDb;
using Infrastructure.Services.MongoDb;
using Microsoft.Extensions.Options;

namespace Infrastructure.IntegrationTests.Services.MongoDb;

[Collection(MongoCollection.Name)]
public class EndUserServiceTests(MongoDbFixture fixture) : IntegrationTestBase
{
    [DockerFact]
    public Task UserQueriesRespectScope() => EndUserAccessChecks.UserQueriesRespectScopeAsync(NewService());

    [DockerFact]
    public Task PropertyWritesRespectScope() => EndUserAccessChecks.PropertyWritesRespectScopeAsync(NewService());

    private EndUserService NewService() => new(new MongoDbClient(Options.Create(new MongoDbOptions
    {
        ConnectionString = fixture.ConnectionString,
        Database = $"be-end-user-{Guid.NewGuid():N}"
    })));
}
