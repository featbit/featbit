using System.Net;
using System.Net.Http.Json;
using Api.Authorization;
using Application.Services;
using Domain.Policies;
using Domain.Resources;
using Mediator;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moq;

namespace Application.IntegrationTests.Controllers;

[Trait("Category", "Host")]
[Collection(nameof(TestApp))]
public class ReleaseHealthPermissionTests(ReleaseHealthPermissionTests.App app)
    : IClassFixture<ReleaseHealthPermissionTests.App>
{
    private static readonly Guid Id = Guid.NewGuid();
    private static readonly string Metrics = $"projects/{Id}/release-health/metrics";
    private static readonly string Sources = $"envs/{Id}/release-health/metric-sources";
    private static readonly string Binding = $"envs/{Id}/release-health/metrics/{Id}/source-binding";
    private static readonly string Monitor = $"envs/{Id}/release-health/metrics/{Id}/monitor";
    private static readonly string Mappings = $"envs/{Id}/release-health/feature-flags/f/metric-mappings";

    private static readonly string[] AllPermissions =
    [
        Permissions.CanAccessProject, Permissions.CanAccessEnv,
        Permissions.ManageReleaseMetrics, Permissions.ManageReleaseMetricSources,
        Permissions.ManageReleaseMetricMonitors, Permissions.UpdateFlagReleaseMetrics
    ];

    /// <summary>
    /// Every release health API and the permission it needs besides access to the project or environment.
    /// </summary>
    public static TheoryData<string, string, string?> Apis => new()
    {
        { "GET", Metrics, null },
        { "GET", $"{Metrics}/{Id}", null },
        { "POST", Metrics, Permissions.ManageReleaseMetrics },
        { "PUT", $"{Metrics}/{Id}", Permissions.ManageReleaseMetrics },
        { "DELETE", $"{Metrics}/{Id}", Permissions.ManageReleaseMetrics },

        { "GET", Sources, null },
        { "GET", $"{Sources}/{Id}", null },
        { "POST", Sources, Permissions.ManageReleaseMetricSources },
        { "PUT", $"{Sources}/{Id}", Permissions.ManageReleaseMetricSources },
        { "POST", $"{Sources}/{Id}/test", Permissions.ManageReleaseMetricSources },
        { "DELETE", $"{Sources}/{Id}", Permissions.ManageReleaseMetricSources },

        { "GET", Binding, null },
        { "GET", $"{Binding}/history", null },
        { "PUT", Binding, Permissions.ManageReleaseMetricSources },
        { "POST", $"{Binding}/preview", Permissions.ManageReleaseMetricSources },

        { "GET", Monitor, null },
        { "GET", $"{Monitor}/points", null },
        { "PUT", $"{Monitor}/pause", Permissions.ManageReleaseMetricMonitors },
        { "PUT", $"{Monitor}/resume", Permissions.ManageReleaseMetricMonitors },

        { "GET", Mappings, null },
        { "GET", $"{Mappings}/{Id}", null },
        { "POST", Mappings, Permissions.UpdateFlagReleaseMetrics },
        { "PUT", $"{Mappings}/{Id}/rules", Permissions.UpdateFlagReleaseMetrics },
        { "DELETE", $"{Mappings}/{Id}", Permissions.UpdateFlagReleaseMetrics },

        { "GET", $"envs/{Id}/release-health/feature-flags/f/alerts", null }
    };

    [Theory]
    [MemberData(nameof(Apis))]
    public async Task Api_NeedsExactlyItsPermissions(string method, string url, string? permission)
    {
        var access = url.StartsWith("projects") ? Permissions.CanAccessProject : Permissions.CanAccessEnv;
        string[] needed = permission == null ? [access] : [access, permission];

        Assert.Equal(HttpStatusCode.OK, await SendAsync(method, url, needed));
        foreach (var missing in needed)
        {
            Assert.Equal(HttpStatusCode.Forbidden, await SendAsync(method, url, AllPermissions.Except([missing])));
        }
    }

    /// <summary>
    /// The APIs that record their change in the audit logs.
    /// </summary>
    public static TheoryData<string, string> Changes => new()
    {
        { "POST", Metrics },
        { "PUT", $"{Metrics}/{Id}" },
        { "DELETE", $"{Metrics}/{Id}" },

        { "POST", Sources },
        { "PUT", $"{Sources}/{Id}" },
        { "DELETE", $"{Sources}/{Id}" },

        { "PUT", Binding },

        { "PUT", $"{Monitor}/pause" },
        { "PUT", $"{Monitor}/resume" },

        { "POST", Mappings },
        { "PUT", $"{Mappings}/{Id}/rules" },
        { "DELETE", $"{Mappings}/{Id}" }
    };

    [Theory]
    [MemberData(nameof(Changes))]
    public async Task Change_PassesTheWorkspaceAndOrganizationToItsCommand(string method, string url)
    {
        // All tests of this class share the sender, so remove the commands of earlier requests.
        app.Sender.Invocations.Clear();

        Assert.Equal(HttpStatusCode.OK, await SendAsync(method, url, AllPermissions));

        dynamic command = Assert.Single(app.Sender.Invocations).Arguments[0]!;
        Assert.Equal(TestWorkspace.Id, (Guid)command.WorkspaceId);
        Assert.Equal(TestWorkspace.OrganizationId, (Guid)command.OrgId);
    }

    private async Task<HttpStatusCode> SendAsync(string method, string url, IEnumerable<string> permissions)
    {
        app.Statement.Actions = permissions.ToArray();
        using var client = await app.CreateAuthenticatedClientAsync();
        using var request = new HttpRequestMessage(new HttpMethod(method), $"/api/v1/{url}");
        if (method is "POST" or "PUT")
        {
            request.Content = JsonContent.Create(new { });
        }

        using var response = await client.SendAsync(request);
        return response.StatusCode;
    }

    public sealed class App : PermissionCheckTestApp
    {
        public new Mock<ISender> Sender { get; } = new();

        public PolicyStatement Statement { get; } =
            new() { ResourceType = ResourceTypes.Env, Effect = EffectType.Allow, Actions = [], Resources = ["*"] };

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.ConfigureServices(services =>
            {
                var orgId = TestWorkspace.OrganizationId;
                var targets = new Mock<IPermissionTargetResolver>();
                targets.Setup(x => x.ResolveProjectAsync(Id)).ReturnsAsync(new PermissionTarget("project/p", orgId));
                targets.Setup(x => x.ResolveEnvironmentAsync(Id))
                    .ReturnsAsync(new PermissionTarget("project/p:env/e", orgId));
                targets.Setup(x => x.ResolveFlagAsync(Id, "f"))
                    .ReturnsAsync(new PermissionTarget("project/p:env/e:flag/f", orgId));
                var members = new Mock<IMemberService>();
                members.Setup(x => x.GetPermissionsAsync(orgId, TestUser.Id)).ReturnsAsync(() => [Statement]);

                services.Replace(ServiceDescriptor.Singleton(targets.Object));
                services.Replace(ServiceDescriptor.Singleton(members.Object));
                services.Replace(ServiceDescriptor.Scoped<IPermissionChecker, DefaultPermissionChecker>());
                // an allowed request returns an empty result
                services.Replace(ServiceDescriptor.Singleton(Sender.Object));
            });
        }
    }
}
