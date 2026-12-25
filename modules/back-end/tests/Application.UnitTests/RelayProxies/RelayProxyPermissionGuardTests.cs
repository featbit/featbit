using Application.Bases.Exceptions;
using Application.RelayProxies;
using Application.Services;
using Domain.Projects;
using Environment = Domain.Environments.Environment;

namespace Application.UnitTests.RelayProxies;

public class RelayProxyPermissionGuardTests
{
    private readonly Guid _orgId = Guid.NewGuid();
    private readonly Environment _prod = new(Guid.NewGuid(), "Production", "prod");
    private readonly Environment _dev = new(Guid.NewGuid(), "Development", "dev");
    private readonly RelayProxyPermissionGuard _guard;

    public RelayProxyPermissionGuardTests()
    {
        var projects = new Mock<IProjectService>();
        projects.Setup(x => x.GetListAsync(_orgId)).ReturnsAsync([
            new ProjectWithEnvs { Environments = [_prod] },
            new ProjectWithEnvs { Environments = [_dev] }
        ]);
        _guard = new RelayProxyPermissionGuard(projects.Object);
    }

    [Fact]
    public async Task AllowsEnvironmentsFromMultipleProjectsInOrganization()
    {
        var payload = new CreateRelayProxyPayload { Scopes = [_prod.Id.ToString(), _dev.Id.ToString()] };

        await _guard.EnsureScopesAllowedAsync(_orgId, payload);
    }

    [Fact]
    public async Task RejectsScopesContainingAnEnvironmentOutsideOrganization()
    {
        var payload = new CreateRelayProxyPayload { Scopes = [_prod.Id.ToString(), Guid.NewGuid().ToString()] };

        await Assert.ThrowsAsync<ForbiddenException>(() => _guard.EnsureScopesAllowedAsync(_orgId, payload));
    }

    [Fact]
    public async Task AllEnvironmentsIgnoresExplicitScopes()
    {
        var payload = new CreateRelayProxyPayload { IsAllEnvs = true, Scopes = [Guid.NewGuid().ToString()] };

        await _guard.EnsureScopesAllowedAsync(_orgId, payload);
    }
}
