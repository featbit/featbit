using Domain.EndUsers;
using Domain.Projects;
using Infrastructure.IntegrationTests.Fixtures;
using Infrastructure.Persistence.MongoDb;
using Infrastructure.Services.MongoDb;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MongoDB.Driver;
using MongoDB.Driver.Linq;
using Environment = Domain.Environments.Environment;

namespace Infrastructure.IntegrationTests.Services.MongoDb;

[Collection(MongoCollection.Name)]
public class ProjectServiceTests : IntegrationTestBase
{
    private readonly MongoDbFixture _fixture;

    public ProjectServiceTests(MongoDbFixture fixture)
    {
        _fixture = fixture;
    }

    private (ProjectService project, EnvironmentService env, MongoDbClient client) NewServices()
    {
        var client = new MongoDbClient(Options.Create(new MongoDbOptions
        {
            ConnectionString = _fixture.ConnectionString,
            Database = $"be-proj-{Guid.NewGuid():N}"
        }));
        var envService = new EnvironmentService(client, NullLogger<EnvironmentService>.Instance);
        var projectService = new ProjectService(client, envService);
        return (projectService, envService, client);
    }

    private static Environment[] NewEnvsOutOfOrder(Guid projectId)
    {
        var now = DateTime.UtcNow;
        return
        [
            new Environment(projectId, "Newest", "newest") { CreatedAt = now },
            new Environment(projectId, "Oldest", "oldest") { CreatedAt = now.AddDays(-2) },
            new Environment(projectId, "Middle", "middle") { CreatedAt = now.AddDays(-1) }
        ];
    }

    [DockerFact]
    public async Task HasKeyBeenUsedAsync_KeyExistsInOrganization_ReturnsTrue()
    {
        var (sut, _, _) = NewServices();
        var orgId = Guid.NewGuid();
        await sut.AddOneAsync(new Project(orgId, "P", "Existing"));

        Assert.True(await sut.HasKeyBeenUsedAsync(orgId, "EXISTING"));
        Assert.False(await sut.HasKeyBeenUsedAsync(Guid.NewGuid(), "Existing"));
    }

    [DockerFact]
    public async Task GetWithEnvsAsync_ProjectWithEnvironments_ReturnsProjectAndEnvList()
    {
        var (sut, env, client) = NewServices();
        var orgId = Guid.NewGuid();
        var project = new Project(orgId, "P", "p");
        await sut.AddOneAsync(project);
        await env.AddManyWithBuiltInPropsAsync(
        [
            new Environment(project.Id, "Dev", "dev"),
            new Environment(project.Id, "Prod", "prod")
        ]);

        var result = await sut.GetWithEnvsAsync(orgId, project.Id);
        Assert.Null(await sut.GetWithEnvsAsync(Guid.NewGuid(), project.Id));

        Assert.NotNull(result);
        Assert.Equal(project.Id, result!.Id);
        Assert.Equal(2, result.Environments.Count());
    }

    [DockerFact]
    public async Task GetWithEnvsAsync_MultipleEnvironments_OrdersByCreatedAt()
    {
        var (sut, env, _) = NewServices();
        var orgId = Guid.NewGuid();
        var project = new Project(orgId, "P", "p");
        await sut.AddOneAsync(project);
        await env.AddManyWithBuiltInPropsAsync(NewEnvsOutOfOrder(project.Id));

        var result = await sut.GetWithEnvsAsync(orgId, project.Id);

        Assert.Equal(["oldest", "middle", "newest"], result!.Environments.Select(x => x.Key));
    }

    [DockerFact]
    public async Task GetWithEnvsAsync_UnknownProject_ReturnsNull()
    {
        var (sut, _, _) = NewServices();

        var result = await sut.GetWithEnvsAsync(Guid.NewGuid(), Guid.NewGuid());

        Assert.Null(result);
    }

    [DockerFact]
    public async Task GetListAsync_ByOrganization_OrdersByCreatedAtDescending()
    {
        var (sut, _, _) = NewServices();
        var orgId = Guid.NewGuid();
        var older = new Project(orgId, "A", "a") { CreatedAt = DateTime.UtcNow.AddDays(-1) };
        var newer = new Project(orgId, "B", "b") { CreatedAt = DateTime.UtcNow };
        var otherOrg = new Project(Guid.NewGuid(), "X", "x");
        await sut.AddManyAsync([older, newer, otherOrg]);

        var list = (await sut.GetListAsync(orgId)).ToArray();

        Assert.Equal(2, list.Length);
        Assert.Equal("b", list[0].Key);
        Assert.Equal("a", list[1].Key);
    }

    [DockerFact]
    public async Task GetListAsync_MultipleEnvironments_OrdersByCreatedAt()
    {
        var (sut, env, _) = NewServices();
        var orgId = Guid.NewGuid();
        var project = new Project(orgId, "P", "p");
        await sut.AddOneAsync(project);
        await env.AddManyWithBuiltInPropsAsync(NewEnvsOutOfOrder(project.Id));

        var result = (await sut.GetListAsync(orgId)).Single();

        Assert.Equal(["oldest", "middle", "newest"], result.Environments.Select(x => x.Key));
    }

    [DockerFact]
    public async Task AddWithEnvsAsync_PersistsProjectEnvironmentsAndBuiltInProperties()
    {
        var (sut, _, client) = NewServices();
        var orgId = Guid.NewGuid();
        var project = new Project(orgId, "P", "p");

        var result = await sut.AddWithEnvsAsync(project, ["Dev", "Prod"]);

        Assert.Equal(2, result.Environments.Count());
        var storedEnvs = await client.QueryableOf<Environment>()
            .Where(x => x.ProjectId == project.Id).ToListAsync();
        Assert.Equal(2, storedEnvs.Count);
        var props = await client.QueryableOf<EndUserProperty>()
            .Where(x => storedEnvs.Select(e => e.Id).Contains(x.EnvId)).CountAsync();
        Assert.True(props > 0);
    }

    [DockerFact]
    public async Task DeleteAsync_DeletesProjectAndItsEnvironments()
    {
        var (sut, _, client) = NewServices();
        var project = new Project(Guid.NewGuid(), "P", "p");
        await sut.AddWithEnvsAsync(project, ["Dev"]);

        await sut.DeleteAsync(project.Id);

        Assert.False(await client.QueryableOf<Project>().AnyAsync(x => x.Id == project.Id));
        Assert.False(await client.QueryableOf<Environment>().AnyAsync(x => x.ProjectId == project.Id));
    }
}
