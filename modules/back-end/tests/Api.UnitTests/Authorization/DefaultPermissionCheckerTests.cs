using Api.Authorization;
using Application.Services;
using Domain.Policies;
using Domain.Resources;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Logging.Abstractions;

namespace Api.UnitTests.Authorization;

public class DefaultPermissionCheckerTests
{
    [Theory]
    [InlineData("project", "own", true)]
    [InlineData("env", "own", true)]
    [InlineData("flag", "own", true)]
    [InlineData("segment", "own", true)]
    [InlineData("project", "foreign", false)]
    [InlineData("env", "foreign", false)]
    [InlineData("flag", "foreign", false)]
    [InlineData("segment", "foreign", false)]
    [InlineData("flag", "missing-org", false)]
    [InlineData("flag", "missing-resource", false)]
    [InlineData("flag", "blank-rn", false)]
    public async Task ResourceOwnershipIsRequiredEvenWithWildcardPolicy(string type, string ownership, bool allowed)
    {
        var (sut, targetResolver, permissions) = BuildSut();
        var id = Guid.NewGuid();
        var rn = ownership == "blank-rn" ? " " : "project/p:env/e:flag/f";
        PermissionTarget? resource = ownership == "missing-resource" ? null : new PermissionTarget(rn,
            ownership == "missing-org" ? null : ownership == "foreign" ? Guid.NewGuid() : OrganizationId);
        targetResolver.Setup(x => x.ResolveProjectAsync(id)).ReturnsAsync(resource);
        targetResolver.Setup(x => x.ResolveEnvironmentAsync(id)).ReturnsAsync(resource);
        targetResolver.Setup(x => x.ResolveFlagAsync(id, "f")).ReturnsAsync(resource);
        targetResolver.Setup(x => x.ResolveSegmentAsync(id, id)).ReturnsAsync(resource);
        permissions.Setup(x => x.GetAsync(It.IsAny<HttpContext>())).ReturnsAsync(
            [new PolicyStatement { ResourceType = ResourceTypes.All, Effect = EffectType.Allow, Actions = ["*"], Resources = ["*"] }]);
        var permission = type switch
        {
            "project" => Permissions.DeleteProject, "env" => Permissions.CanAccessEnv,
            "segment" => Permissions.DeleteSegment, _ => Permissions.ToggleFlag
        };
        var context = BuildHttpContext(("projectId", id), ("envId", id), ("key", "f"), ("segmentId", id));
        Assert.Equal(allowed, await sut.IsGrantedAsync(context, new PermissionRequirement(permission)));
        if (!allowed) permissions.VerifyNoOtherCalls();
    }

    private static readonly Guid OrganizationId = Guid.NewGuid();

    private static PolicyStatement[] AllowStatement(string permission, string resourcePattern) =>
    [
        new PolicyStatement
        {
            Id = Guid.NewGuid().ToString(),
            ResourceType = Permissions.ResourceMap[permission],
            Effect = EffectType.Allow,
            Actions = new[] { permission },
            Resources = new[] { resourcePattern }
        }
    ];

    private static (DefaultPermissionChecker sut,
        Mock<IPermissionTargetResolver> targetResolver,
        Mock<IRequestPermissions> requestPermissions) BuildSut()
    {
        var targetResolver = new Mock<IPermissionTargetResolver>();
        var requestPermissions = new Mock<IRequestPermissions>();
        var sut = new DefaultPermissionChecker(
            targetResolver.Object,
            requestPermissions.Object,
            NullLogger<DefaultPermissionChecker>.Instance);
        return (sut, targetResolver, requestPermissions);
    }

    private static HttpContext BuildHttpContext(params (string key, object value)[] routeValues)
    {
        var ctx = new DefaultHttpContext();
        ctx.Request.Headers[Api.ApiConstants.OrgIdHeaderKey] = OrganizationId.ToString();
        var rd = new RouteData();
        foreach (var (key, value) in routeValues)
        {
            rd.Values[key] = value;
        }
        ctx.Features.Set<IRoutingFeature>(new RoutingFeature { RouteData = rd });
        // DefaultHttpContext.Request.RouteValues reads from the feature; set values directly:
        ctx.Request.RouteValues = rd.Values;
        return ctx;
    }

    private sealed class RoutingFeature : IRoutingFeature
    {
        public RouteData? RouteData { get; set; }
    }

    [Fact]
    public async Task IsGranted_NoStatements_ReturnsFalse()
    {
        var (sut, _, perms) = BuildSut();
        var req = new PermissionRequirement(Permissions.CreateFlag);
        perms.Setup(x => x.GetAsync(It.IsAny<HttpContext>()))
            .ReturnsAsync(Array.Empty<PolicyStatement>());

        var http = BuildHttpContext(("envId", Guid.NewGuid().ToString()), ("key", "flag"));
        var result = await sut.IsGrantedAsync(http, req);

        Assert.False(result);
    }

    [Fact]
    public async Task IsGranted_WorkspacePermission_UsesWorkspaceWildcardRn()
    {
        var (sut, _, perms) = BuildSut();
        var req = new PermissionRequirement(Permissions.UpdateWorkspaceGeneralSettings);
        perms.Setup(x => x.GetAsync(It.IsAny<HttpContext>()))
            .ReturnsAsync(AllowStatement(Permissions.UpdateWorkspaceGeneralSettings, "workspace/*"));

        var result = await sut.IsGrantedAsync(BuildHttpContext(), req);

        Assert.True(result);
    }

    [Fact]
    public async Task IsGranted_IamPermission_UsesIamWildcardRn()
    {
        var (sut, _, perms) = BuildSut();
        var req = new PermissionRequirement(Permissions.CanManageIAM);
        perms.Setup(x => x.GetAsync(It.IsAny<HttpContext>()))
            .ReturnsAsync(AllowStatement(Permissions.CanManageIAM, "iam/*"));

        var result = await sut.IsGrantedAsync(BuildHttpContext(), req);

        Assert.True(result);
    }

    [Fact]
    public async Task IsGranted_AccessTokenPermission_UsesAccessTokenWildcardRn()
    {
        var (sut, _, perms) = BuildSut();
        var req = new PermissionRequirement(Permissions.ListAccessTokens);
        perms.Setup(x => x.GetAsync(It.IsAny<HttpContext>()))
            .ReturnsAsync(AllowStatement(Permissions.ListAccessTokens, RN.ForAccessToken()));

        var result = await sut.IsGrantedAsync(BuildHttpContext(), req);

        Assert.True(result);
    }

    [Fact]
    public async Task IsGranted_OrganizationPermission_UsesOrganizationWildcardRn()
    {
        var (sut, _, perms) = BuildSut();
        var req = new PermissionRequirement(Permissions.CreateOrg);
        perms.Setup(x => x.GetAsync(It.IsAny<HttpContext>()))
            .ReturnsAsync(AllowStatement(Permissions.CreateOrg, RN.ForOrganization()));

        var result = await sut.IsGrantedAsync(BuildHttpContext(), req);

        Assert.True(result);
    }

    [Fact]
    public async Task IsGranted_RelayProxyPermission_UsesRelayProxyWildcardRn()
    {
        var (sut, _, perms) = BuildSut();
        var req = new PermissionRequirement(Permissions.ListRelayProxies);
        perms.Setup(x => x.GetAsync(It.IsAny<HttpContext>()))
            .ReturnsAsync(AllowStatement(Permissions.ListRelayProxies, RN.ForRelayProxy()));

        var result = await sut.IsGrantedAsync(BuildHttpContext(), req);

        Assert.True(result);
    }

    [Fact]
    public async Task IsGranted_CreateProject_UsesProjectWildcardRn()
    {
        var (sut, _, perms) = BuildSut();
        var req = new PermissionRequirement(Permissions.CreateProject);
        perms.Setup(x => x.GetAsync(It.IsAny<HttpContext>()))
            .ReturnsAsync(AllowStatement(Permissions.CreateProject, "project/*"));

        var result = await sut.IsGrantedAsync(BuildHttpContext(), req);

        Assert.True(result);
    }

    [Fact]
    public async Task IsGranted_ProjectPermission_LooksUpProjectRnByRouteId()
    {
        var projectId = Guid.NewGuid();
        var projectRn = $"project/{projectId}";
        var (sut, targetResolver, perms) = BuildSut();
        targetResolver.Setup(x => x.ResolveProjectAsync(projectId)).ReturnsAsync(new PermissionTarget(projectRn, OrganizationId));
        perms.Setup(x => x.GetAsync(It.IsAny<HttpContext>()))
            .ReturnsAsync(AllowStatement(Permissions.DeleteProject, projectRn));

        var req = new PermissionRequirement(Permissions.DeleteProject);
        var http = BuildHttpContext(("projectId", projectId.ToString()));

        var result = await sut.IsGrantedAsync(http, req);

        Assert.True(result);
        targetResolver.Verify(x => x.ResolveProjectAsync(projectId), Times.Once);
    }

    [Fact]
    public async Task IsGranted_ProjectPermission_InvalidProjectIdInRoute_ReturnsFalseWithoutLookup()
    {
        var (sut, targetResolver, perms) = BuildSut();
        var req = new PermissionRequirement(Permissions.DeleteProject);
        var http = BuildHttpContext(("projectId", "not-a-guid"));

        var result = await sut.IsGrantedAsync(http, req);

        Assert.False(result);
        targetResolver.Verify(x => x.ResolveProjectAsync(It.IsAny<Guid>()), Times.Never);
        perms.Verify(x => x.GetAsync(It.IsAny<HttpContext>()), Times.Never);
    }

    [Fact]
    public async Task IsGranted_CreateEnv_AppendsEnvWildcardToProjectRn()
    {
        var projectId = Guid.NewGuid();
        var projectRn = $"project/{projectId}";
        var (sut, targetResolver, perms) = BuildSut();
        targetResolver.Setup(x => x.ResolveProjectAsync(projectId)).ReturnsAsync(new PermissionTarget(projectRn, OrganizationId));
        perms.Setup(x => x.GetAsync(It.IsAny<HttpContext>()))
            .ReturnsAsync(AllowStatement(Permissions.CreateEnv, projectRn));

        var req = new PermissionRequirement(Permissions.CreateEnv);
        var http = BuildHttpContext(("projectId", projectId.ToString()));

        var result = await sut.IsGrantedAsync(http, req);

        Assert.True(result);
    }

    [Fact]
    public async Task IsGranted_EnvPermission_LooksUpEnvRnByRouteId()
    {
        var envId = Guid.NewGuid();
        var envRn = $"project/p:env/{envId}";
        var (sut, targetResolver, perms) = BuildSut();
        targetResolver.Setup(x => x.ResolveEnvironmentAsync(envId)).ReturnsAsync(new PermissionTarget(envRn, OrganizationId));
        perms.Setup(x => x.GetAsync(It.IsAny<HttpContext>()))
            .ReturnsAsync(AllowStatement(Permissions.DeleteEnv, envRn));

        var req = new PermissionRequirement(Permissions.DeleteEnv);
        var http = BuildHttpContext(("envId", envId.ToString()));

        var result = await sut.IsGrantedAsync(http, req);

        Assert.True(result);
        targetResolver.Verify(x => x.ResolveEnvironmentAsync(envId), Times.Once);
    }

    [Fact]
    public async Task IsGranted_EnvPermission_InvalidEnvIdInRoute_ReturnsFalseWithoutLookup()
    {
        var (sut, targetResolver, perms) = BuildSut();
        var req = new PermissionRequirement(Permissions.DeleteEnv);
        var http = BuildHttpContext(("envId", "not-a-guid"));

        var result = await sut.IsGrantedAsync(http, req);

        Assert.False(result);
        targetResolver.Verify(x => x.ResolveEnvironmentAsync(It.IsAny<Guid>()), Times.Never);
        perms.Verify(x => x.GetAsync(It.IsAny<HttpContext>()), Times.Never);
    }

    [Fact]
    public async Task IsGranted_FlagPermission_WithEnvIdButNoKey_UsesEnvLevelFlagWildcard()
    {
        var envId = Guid.NewGuid();
        var envRn = $"project/p:env/{envId}";
        var allFlagRN = $"{envRn}:flag/*";
        var (sut, targetResolver, perms) = BuildSut();
        targetResolver.Setup(x => x.ResolveEnvironmentAsync(envId)).ReturnsAsync(new PermissionTarget(envRn, OrganizationId));
        perms.Setup(x => x.GetAsync(It.IsAny<HttpContext>()))
            .ReturnsAsync(AllowStatement(Permissions.CreateFlag, allFlagRN));

        var req = new PermissionRequirement(Permissions.CreateFlag);
        var http = BuildHttpContext(("envId", envId.ToString()));

        var result = await sut.IsGrantedAsync(http, req);

        Assert.True(result);
    }

    [Fact]
    public async Task IsGranted_FlagPermission_WithEnvIdAndKey_UsesFullFlagRn()
    {
        var envId = Guid.NewGuid();
        var key = "my-flag";
        var flagRn = $"project/p:env/{envId}:flag/{key}";
        var (sut, targetResolver, perms) = BuildSut();
        targetResolver.Setup(x => x.ResolveFlagAsync(envId, key)).ReturnsAsync(new PermissionTarget(flagRn, OrganizationId));
        perms.Setup(x => x.GetAsync(It.IsAny<HttpContext>()))
            .ReturnsAsync(AllowStatement(Permissions.ToggleFlag, flagRn));

        var req = new PermissionRequirement(Permissions.ToggleFlag);
        var http = BuildHttpContext(("envId", envId.ToString()), ("key", key));

        var result = await sut.IsGrantedAsync(http, req);

        Assert.True(result);
        targetResolver.Verify(x => x.ResolveFlagAsync(envId, key), Times.Once);
        targetResolver.Verify(x => x.ResolveEnvironmentAsync(It.IsAny<Guid>()), Times.Never);
    }

    [Fact]
    public async Task IsGranted_FlagPermission_MissingEnvId_ReturnsFalse()
    {
        var (sut, targetResolver, perms) = BuildSut();
        var req = new PermissionRequirement(Permissions.CreateFlag);

        var result = await sut.IsGrantedAsync(BuildHttpContext(), req);

        Assert.False(result);
        targetResolver.Verify(x => x.ResolveFlagAsync(It.IsAny<Guid>(), It.IsAny<string>()), Times.Never);
        targetResolver.Verify(x => x.ResolveEnvironmentAsync(It.IsAny<Guid>()), Times.Never);
        perms.Verify(x => x.GetAsync(It.IsAny<HttpContext>()), Times.Never);
    }

    [Fact]
    public async Task IsGranted_SegmentPermission_WithEnvIdButNoSegmentId_UsesEnvLevelSegmentWildcard()
    {
        var envId = Guid.NewGuid();
        var envRn = $"project/p:env/{envId}";
        var allSegmentRN = $"{envRn}:segment/*";
        var (sut, targetResolver, perms) = BuildSut();
        targetResolver.Setup(x => x.ResolveEnvironmentAsync(envId)).ReturnsAsync(new PermissionTarget(envRn, OrganizationId));
        perms.Setup(x => x.GetAsync(It.IsAny<HttpContext>()))
            .ReturnsAsync(AllowStatement(Permissions.CreateSegment, allSegmentRN));

        var req = new PermissionRequirement(Permissions.CreateSegment);
        var http = BuildHttpContext(("envId", envId.ToString()));

        var result = await sut.IsGrantedAsync(http, req);

        Assert.True(result);
    }

    [Fact]
    public async Task IsGranted_SegmentPermission_WithEnvIdAndSegmentId_UsesFullSegmentRn()
    {
        var envId = Guid.NewGuid();
        var segmentId = Guid.NewGuid();
        var segmentRn = $"project/p:env/{envId}:segment/{segmentId}";
        var allSegmentRN = $"project/p:env/{envId}:segment/*";
        var (sut, targetResolver, perms) = BuildSut();
        targetResolver.Setup(x => x.ResolveSegmentAsync(envId, segmentId)).ReturnsAsync(new PermissionTarget(segmentRn, OrganizationId));
        perms.Setup(x => x.GetAsync(It.IsAny<HttpContext>()))
            .ReturnsAsync(AllowStatement(Permissions.DeleteSegment, allSegmentRN));

        var req = new PermissionRequirement(Permissions.DeleteSegment);
        var http = BuildHttpContext(
            ("envId", envId.ToString()),
            ("segmentId", segmentId.ToString()));

        var result = await sut.IsGrantedAsync(http, req);

        Assert.True(result);
    }

    [Fact]
    public async Task IsGranted_SegmentPermission_InvalidSegmentId_ReturnsFalse()
    {
        var (sut, targetResolver, perms) = BuildSut();
        var req = new PermissionRequirement(Permissions.DeleteSegment);
        var http = BuildHttpContext(
            ("envId", Guid.NewGuid().ToString()),
            ("segmentId", "not-a-guid"));

        var result = await sut.IsGrantedAsync(http, req);

        Assert.False(result);
        targetResolver.Verify(x => x.ResolveSegmentAsync(It.IsAny<Guid>(), It.IsAny<Guid>()), Times.Never);
        perms.Verify(x => x.GetAsync(It.IsAny<HttpContext>()), Times.Never);
    }

    [Fact]
    public async Task IsGranted_ManageReleaseMetrics_OnlyInAllowedProject()
    {
        var (projectA, projectB) = (Guid.NewGuid(), Guid.NewGuid());
        var (sut, targetResolver, perms) = BuildSut();
        targetResolver.Setup(x => x.ResolveProjectAsync(projectA)).ReturnsAsync(new PermissionTarget("project/a", OrganizationId));
        targetResolver.Setup(x => x.ResolveProjectAsync(projectB)).ReturnsAsync(new PermissionTarget("project/b", OrganizationId));
        perms.Setup(x => x.GetAsync(It.IsAny<HttpContext>()))
            .ReturnsAsync(AllowStatement(Permissions.ManageReleaseMetrics, "project/a"));

        var req = new PermissionRequirement(Permissions.ManageReleaseMetrics);

        // the metric's own id is also in the route
        Assert.True(await sut.IsGrantedAsync(BuildHttpContext(("projectId", projectA), ("id", Guid.NewGuid())), req));
        Assert.False(await sut.IsGrantedAsync(BuildHttpContext(("projectId", projectB), ("id", Guid.NewGuid())), req));
    }

    [Theory]
    [InlineData(Permissions.ManageReleaseMetricSources, "id")]
    [InlineData(Permissions.ManageReleaseMetricSources, "metricId")]
    [InlineData(Permissions.ManageReleaseMetricMonitors, "metricId")]
    public async Task IsGranted_ReleaseMetricEnvPermission_OnlyInAllowedEnv(string permission, string idRouteKey)
    {
        var (dev, prod) = (Guid.NewGuid(), Guid.NewGuid());
        var (sut, targetResolver, perms) = BuildSut();
        targetResolver.Setup(x => x.ResolveEnvironmentAsync(dev)).ReturnsAsync(new PermissionTarget("project/p:env/dev", OrganizationId));
        targetResolver.Setup(x => x.ResolveEnvironmentAsync(prod)).ReturnsAsync(new PermissionTarget("project/p:env/prod", OrganizationId));
        perms.Setup(x => x.GetAsync(It.IsAny<HttpContext>()))
            .ReturnsAsync(AllowStatement(permission, "project/p:env/dev"));

        var req = new PermissionRequirement(permission);

        Assert.True(await sut.IsGrantedAsync(BuildHttpContext(("envId", dev), (idRouteKey, Guid.NewGuid())), req));
        Assert.False(await sut.IsGrantedAsync(BuildHttpContext(("envId", prod), (idRouteKey, Guid.NewGuid())), req));
    }

    [Fact]
    public async Task IsGranted_UpdateFlagReleaseMetrics_DenyBlocksOnlyThatFlag()
    {
        var envId = Guid.NewGuid();
        var (sut, targetResolver, perms) = BuildSut();
        targetResolver.Setup(x => x.ResolveFlagAsync(envId, It.IsAny<string>()))
            .ReturnsAsync((Guid _, string key) => new PermissionTarget($"project/p:env/prod:flag/{key}", OrganizationId));
        var deny = AllowStatement(Permissions.UpdateFlagReleaseMetrics, "project/p:env/prod:flag/checkout")[0];
        deny.Effect = EffectType.Deny;
        perms.Setup(x => x.GetAsync(It.IsAny<HttpContext>()))
            .ReturnsAsync([.. AllowStatement(Permissions.UpdateFlagReleaseMetrics, "project/p:env/prod:flag/*"), deny]);

        var req = new PermissionRequirement(Permissions.UpdateFlagReleaseMetrics);

        // the mapping's own id is also in the route
        Assert.True(await sut.IsGrantedAsync(BuildHttpContext(("envId", envId), ("key", "search"), ("id", Guid.NewGuid())), req));
        Assert.False(await sut.IsGrantedAsync(BuildHttpContext(("envId", envId), ("key", "checkout"), ("id", Guid.NewGuid())), req));
    }
}
