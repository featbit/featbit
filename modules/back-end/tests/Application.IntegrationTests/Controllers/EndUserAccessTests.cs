using System.Net;
using Api.Authorization;
using Application.Bases.Exceptions;
using Application.Services;
using Domain.EndUsers;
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
public class EndUserAccessTests
{
    [Theory]
    [InlineData("denied")]
    [InlineData("foreign")]
    public async Task AllEndUserEndpointsRequireEnvironmentAccess(string access)
    {
        await using var app = new EndUserTestApp(access);
        using var client = await app.CreateAuthenticatedClientAsync();
        var env = $"/api/v1/envs/{app.EnvId}";
        var id = app.User.Id;
        (HttpMethod Method, string Path)[] endpoints =
        [
            (HttpMethod.Get, $"end-users/{id}"),
            (HttpMethod.Post, "end-users/search"),
            (HttpMethod.Post, "end-users/list"),
            (HttpMethod.Put, "end-users"),
            (HttpMethod.Post, "end-users/by-keyIds"),
            (HttpMethod.Get, $"end-users/{id}/flags"),
            (HttpMethod.Get, $"end-users/{id}/segments"),
            (HttpMethod.Get, "end-users/stats"),
            (HttpMethod.Post, "end-users/upload"),
            (HttpMethod.Post, "end-users/download"),
            (HttpMethod.Delete, "end-users"),
            (HttpMethod.Get, "end-user-properties"),
            (HttpMethod.Put, $"end-user-properties/{id}/upsert"),
            (HttpMethod.Delete, $"end-user-properties/{id}")
        ];

        foreach (var (method, path) in endpoints)
        {
            using var request = new HttpRequestMessage(method, $"{env}/{path}");
            using var response = await client.SendAsync(request);
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }

        app.Users.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData("")]
    [InlineData("/flags")]
    [InlineData("/segments")]
    public async Task UserLookupUsesAuthorizedWorkspaceAndEnvironment(string suffix)
    {
        await using var app = new EndUserTestApp("allowed");
        using var client = await app.CreateAuthenticatedClientAsync();
        var id = Guid.NewGuid();
        app.Users.Setup(x => x.GetAsync(TestWorkspace.Id, app.EnvId, id))
            .ThrowsAsync(new EntityNotFoundException(nameof(EndUser), id.ToString()));

        using var response = await client.GetAsync($"/api/v1/envs/{app.EnvId}/end-users/{id}{suffix}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        app.Users.Verify(x => x.GetAsync(TestWorkspace.Id, app.EnvId, id), Times.Once);
        app.Users.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task AuthorizedRequestsReachScopedServices()
    {
        await using var app = new EndUserTestApp("allowed");
        using var client = await app.CreateAuthenticatedClientAsync();
        var path = $"/api/v1/envs/{app.EnvId}";
        var propertyId = Guid.NewGuid();
        app.Users.Setup(x => x.GetAsync(TestWorkspace.Id, app.EnvId, app.User.Id)).ReturnsAsync(app.User);
        app.Users.Setup(x => x.DeletePropertyAsync(app.EnvId, propertyId)).Returns(Task.CompletedTask);

        using var user = await client.GetAsync($"{path}/end-users/{app.User.Id}");
        using var property = await client.DeleteAsync($"{path}/end-user-properties/{propertyId}");

        Assert.Equal(HttpStatusCode.OK, user.StatusCode);
        Assert.Equal(HttpStatusCode.OK, property.StatusCode);
        app.Users.Verify(x => x.GetAsync(TestWorkspace.Id, app.EnvId, app.User.Id), Times.Once);
        app.Users.Verify(x => x.DeletePropertyAsync(app.EnvId, propertyId), Times.Once);
    }

    private sealed class EndUserTestApp(string access) : PermissionCheckTestApp
    {
        public Guid EnvId { get; } = Guid.NewGuid();
        public EndUser User { get; } = new(null, null, "user", "User", []) { Id = Guid.NewGuid() };
        public Mock<IEndUserService> Users { get; } = new(MockBehavior.Strict);

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.ConfigureServices(services =>
            {
                const string rn = "project/p:env/e";
                var resources = new Mock<IPermissionTargetResolver>();
                var orgId = access == "foreign" ? Guid.NewGuid() : TestWorkspace.OrganizationId;
                resources.Setup(x => x.ResolveEnvironmentAsync(EnvId)).ReturnsAsync(new PermissionTarget(rn, orgId));
                var members = new Mock<IMemberService>();
                PolicyStatement[] statements = access == "denied" ? [] :
                [
                    new() { ResourceType = ResourceTypes.Env, Resources = [rn], Actions = [Permissions.CanAccessEnv], Effect = EffectType.Allow }
                ];
                members.Setup(x => x.GetPermissionsAsync(TestWorkspace.OrganizationId, TestUser.Id)).ReturnsAsync(statements);

                User.EnvId = EnvId;
                services.Replace(ServiceDescriptor.Singleton(resources.Object));
                services.Replace(ServiceDescriptor.Singleton(members.Object));
                services.Replace(ServiceDescriptor.Singleton(Users.Object));
                services.Replace(ServiceDescriptor.Scoped<IPermissionChecker, DefaultPermissionChecker>());
                services.Replace(ServiceDescriptor.Scoped<ISender>(sp => sp.GetRequiredService<IMediator>()));
            });
        }
    }
}
