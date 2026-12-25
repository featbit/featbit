using Infrastructure.IntegrationTests.Fixtures;
using Infrastructure.Persistence;
using Infrastructure.Persistence.MongoDb;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Driver;
using Streaming.Services;

namespace Infrastructure.IntegrationTests.Services.MongoDb;

[Collection(MongoCollection.Name)]
public class RelayProxyServiceTests(MongoDbFixture fixture) : RelayProxyServiceTestBase
{
    protected override async Task<IRelayProxyService> SetupAsync()
    {
        var client = new MongoDbClient(Options.Create(new MongoDbOptions
        {
            ConnectionString = fixture.ConnectionString,
            Database = $"ft-relay-{Guid.NewGuid():N}"
        }));
        var db = client.Database;
        static BsonBinaryData Id(Guid id) => new(id, GuidRepresentation.Standard);

        await db.GetCollection<BsonDocument>("Projects").InsertOneAsync(new BsonDocument
        {
            { "_id", Id(ProjectId) }, { "organizationId", Id(OrganizationId) }, { "key", "project" }
        });
        await db.GetCollection<BsonDocument>("Environments").InsertOneAsync(new BsonDocument
        {
            { "_id", Id(EnvId) }, { "projectId", Id(ProjectId) }, { "key", "prod" },
            { "secrets", new BsonArray { new BsonDocument { { "type", "server" }, { "value", SecretValue } } } }
        });
        await db.GetCollection<BsonDocument>("RelayProxies").InsertOneAsync(new BsonDocument
        {
            { "key", ProxyKey }, { "organizationId", Id(OrganizationId) }, { "isAllEnvs", false },
            { "scopes", new BsonArray { EnvId.ToString() } }
        });

        return CreateService(DbProvider.MongoDb, new ServiceCollection().AddSingleton<IMongoDbClient>(client));
    }
}
