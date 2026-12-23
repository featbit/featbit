using Application.Bases.Exceptions;
using Application.EndUsers;
using Application.Services;
using Domain.EndUsers;

namespace Infrastructure.IntegrationTests.Support;

internal static class EndUserAccessChecks
{
    public static async Task UserQueriesRespectScopeAsync(IEndUserService service)
    {
        var workspaceId = Guid.NewGuid();
        var envId = Guid.NewGuid();
        var otherEnvId = Guid.NewGuid();
        var local = new EndUser(null, envId, "local", "Local", []) { Id = Guid.NewGuid() };
        var global = new EndUser(workspaceId, null, "global", "Global", []) { Id = Guid.NewGuid() };
        var otherGlobal = new EndUser(Guid.NewGuid(), null, "foreign-global", "Foreign global", []) { Id = Guid.NewGuid() };
        var otherEnv = new EndUser(workspaceId, otherEnvId, "foreign-env", "Foreign env", []) { Id = Guid.NewGuid() };
        await service.AddManyAsync([local, global, otherGlobal, otherEnv]);

        Assert.Equal(local.Id, (await service.GetAsync(workspaceId, envId, local.Id)).Id);
        Assert.Equal(global.Id, (await service.GetAsync(workspaceId, envId, global.Id)).Id);
        await Assert.ThrowsAsync<EntityNotFoundException>(() => service.GetAsync(workspaceId, envId, otherEnv.Id));
        await Assert.ThrowsAsync<EntityNotFoundException>(() => service.GetAsync(workspaceId, envId, otherGlobal.Id));
        await Assert.ThrowsAsync<EntityNotFoundException>(() => service.GetAsync(workspaceId, envId, Guid.NewGuid()));

        var users = await service.SearchAsync(workspaceId, envId, new EndUserSearchFilter { Limit = 10 });
        Assert.Equal(new[] { local.Id, global.Id }.Order(), users.Select(x => x.Id).Order());

        var globalUsers = await service.SearchAsync(workspaceId, envId,
            new EndUserSearchFilter { GlobalUserOnly = true, Limit = 10 });
        Assert.Equal(global.Id, Assert.Single(globalUsers).Id);
    }

    public static async Task PropertyWritesRespectScopeAsync(IEndUserService service)
    {
        var envId = Guid.NewGuid();
        var otherEnvId = Guid.NewGuid();
        var original = new EndUserProperty(envId, "original") { Id = Guid.NewGuid() };
        await service.UpsertPropertyAsync(original);

        var changed = new EndUserProperty(otherEnvId, "changed") { Id = original.Id };
        await Assert.ThrowsAsync<EntityNotFoundException>(() => service.UpsertPropertyAsync(changed));
        await service.DeletePropertyAsync(otherEnvId, original.Id);

        Assert.Empty(await service.GetPropertiesAsync(otherEnvId));
        Assert.Equal("original", Assert.Single(await service.GetPropertiesAsync(envId)).Name);

        changed.EnvId = envId;
        changed.PresetValues = [new EndUserPresetValue { Id = "one", Value = "1", Description = "one" }];
        changed.UsePresetValuesOnly = true;
        changed.IsDigestField = true;
        changed.Remark = "updated";
        var updated = await service.UpsertPropertyAsync(changed);
        var stored = Assert.Single(await service.GetPropertiesAsync(envId));
        Assert.Equal(original.Id, updated.Id);
        Assert.Equal(original.CreatedAt, updated.CreatedAt, TimeSpan.FromMilliseconds(1));
        Assert.Equal("changed", stored.Name);
        Assert.Equal("1", Assert.Single(stored.PresetValues).Value);
        Assert.True(stored.UsePresetValuesOnly);
        Assert.True(stored.IsDigestField);
        Assert.Equal("updated", stored.Remark);

        await service.DeletePropertyAsync(envId, original.Id);
        await service.DeletePropertyAsync(envId, original.Id);
        Assert.Empty(await service.GetPropertiesAsync(envId));

        var builtIn = new EndUserProperty(envId, "builtin", isBuiltIn: true) { Id = Guid.NewGuid() };
        await service.UpsertPropertyAsync(builtIn);
        await Assert.ThrowsAsync<BusinessException>(() => service.UpsertPropertyAsync(builtIn));
        await Assert.ThrowsAsync<BusinessException>(() => service.DeletePropertyAsync(envId, builtIn.Id));
        Assert.True(Assert.Single(await service.GetPropertiesAsync(envId)).IsBuiltIn);
    }
}
