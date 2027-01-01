using System.Net;
using Application.AuditLogs;
using Application.Bases.Models;
using Application.Services;
using Domain.AuditLogs;
using Domain.Environments;
using Domain.Policies;
using Domain.Resources;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moq;

namespace Application.IntegrationTests.Controllers;

[Trait("Category", "Host")]
[Collection(nameof(TestApp))]
public class AuditLogControllerTests(TestApp app)
{
    private const string ProjectRn = "project/p";
    private const string EnvRn = "project/p:env/e";

    private static readonly Guid ProjectId = Guid.NewGuid();
    private static readonly Guid EnvId = Guid.NewGuid();
    private static readonly string[] AllTypes =
    [
        "FeatureFlag", "Segment", "ReleaseMetric", "ReleaseMetricSource", "ReleaseMetricBinding",
        "ReleaseMetricMonitor", "FlagReleaseMetric"
    ];

    private static readonly PolicyStatement EnvAccess = Allow(Permissions.CanAccessEnv, EnvRn);
    private static readonly PolicyStatement ProjectAccess = Allow(Permissions.CanAccessProject, ProjectRn);
    // This gives no access to the project: access to a project includes its environments, but not the other way around.
    private static readonly PolicyStatement NoProjectAccess = Allow(Permissions.CanAccessProject, EnvRn);

    private readonly Mock<IAuditLogService> _auditLogs = new();

    [Fact]
    public async Task WithoutRefTypes_ReturnsAllTypesOfTheEnvironment()
    {
        var status = await GetListAsync([], EnvAccess, ProjectAccess);

        Assert.Equal(HttpStatusCode.OK, status);
        VerifyQuery(AllTypes, ProjectId);
    }

    [Fact]
    public async Task WithoutRefTypesAndProjectAccess_LeavesOutTheMetricLogs()
    {
        var status = await GetListAsync([], EnvAccess, NoProjectAccess);

        Assert.Equal(HttpStatusCode.OK, status);
        VerifyQuery(AllTypes, projectId: null);
    }

    [Fact]
    public async Task ReleaseMetric_WithProjectAccess_ReturnsTheMetricLogsOfTheProject()
    {
        var status = await GetListAsync(["Segment", "ReleaseMetric"], EnvAccess, ProjectAccess);

        Assert.Equal(HttpStatusCode.OK, status);
        VerifyQuery(["Segment", "ReleaseMetric"], ProjectId);
    }

    [Fact]
    public async Task ReleaseMetric_WithoutProjectAccess_IsForbiddenAndReadsNothing()
    {
        var status = await GetListAsync(["Segment", "ReleaseMetric"], EnvAccess, NoProjectAccess);

        Assert.Equal(HttpStatusCode.Forbidden, status);
        _auditLogs.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task OtherReleaseHealthTypes_NeedOnlyEnvironmentAccess()
    {
        string[] refTypes = ["ReleaseMetricSource", "ReleaseMetricBinding", "ReleaseMetricMonitor", "FlagReleaseMetric"];

        var status = await GetListAsync(refTypes, EnvAccess, NoProjectAccess);

        Assert.Equal(HttpStatusCode.OK, status);
        VerifyQuery(refTypes, projectId: null);
    }

    private static PolicyStatement Allow(string permission, string resource) => new()
    {
        Effect = EffectType.Allow,
        Actions = [permission],
        Resources = [resource]
    };

    private async Task<HttpStatusCode> GetListAsync(string[] refTypes, params PolicyStatement[] permissions)
    {
        _auditLogs
            .Setup(x => x.GetListAsync(It.IsAny<Guid>(), It.IsAny<AuditLogQueryFilter>(), It.IsAny<Guid?>()))
            .ReturnsAsync(new PagedResult<AuditLog>(0, []));

        var environments = new Mock<IEnvironmentService>();
        environments.Setup(x => x.GetResourceDescriptorAsync(EnvId)).ReturnsAsync(new ResourceDescriptor
        {
            Organization = new IdNameKeyProps { Id = TestWorkspace.OrganizationId },
            Project = new IdNameKeyProps { Id = ProjectId, Key = "p" },
            Environment = new IdNameKeyProps { Id = EnvId, Key = "e" }
        });

        var members = new Mock<IMemberService>();
        members.Setup(x => x.GetPermissionsAsync(TestWorkspace.OrganizationId, TestUser.Id)).ReturnsAsync(permissions);

        await using var factory = app.WithServices(services =>
        {
            services.Replace(ServiceDescriptor.Singleton(_auditLogs.Object));
            services.Replace(ServiceDescriptor.Singleton(environments.Object));
            services.Replace(ServiceDescriptor.Singleton(members.Object));
        });
        using var client = await app.CreateAuthenticatedClientAsync(factory, includeTenantContext: true);

        var query = string.Concat(refTypes.Select(x => $"&refTypes={x}"));
        using var response = await client.GetAsync(
            $"/api/v1/audit-logs?scope=Environment&scopeId={EnvId}{query}", TestContext.Current.CancellationToken);

        return response.StatusCode;
    }

    private void VerifyQuery(string[] refTypes, Guid? projectId)
    {
        _auditLogs.Verify(x => x.GetListAsync(
            TestWorkspace.Id,
            It.Is<AuditLogQueryFilter>(filter => filter.RefTypes.SequenceEqual(refTypes)),
            projectId), Times.Once);
        _auditLogs.VerifyNoOtherCalls();
    }
}
