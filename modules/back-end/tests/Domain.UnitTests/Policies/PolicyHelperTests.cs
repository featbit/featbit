using Domain.Policies;
using Domain.Resources;

namespace Domain.UnitTests.Policies;

public class PolicyHelperTests
{
    [Fact]
    public void CanGrant_RequiresCoverageOfTagsBeyondSixteen()
    {
        const string scope = "project/p:env/e:flag/*;";
        PolicyStatement Allow(string tags) =>
            Statement(ResourceTypes.FeatureFlag, EffectType.Allow, [Permissions.ToggleFlag], [scope + tags]);

        var first = string.Join(",", Enumerable.Range(1, 16).Select(i => $"t{i}"));
        var requested = Allow($"{first},t17");

        Assert.True(PolicyHelper.CanGrant([Allow(first), Allow("t17")], [requested]));
        Assert.False(PolicyHelper.CanGrant([Allow(first)], [requested]));
    }

    [Fact]
    public void IsAllowed_DenyMatchesTagBeyondSixteen()
    {
        var owner = Statement(ResourceTypes.All, EffectType.Allow, [], []);
        var deny = Statement(ResourceTypes.FeatureFlag, EffectType.Deny, [Permissions.ToggleFlag], ["flag/*;protected"]);
        var tags = string.Join(",", Enumerable.Range(1, 16).Select(i => $"t{i}"));

        Assert.False(PolicyHelper.IsAllowed([owner, deny], $"flag/foo;{tags},protected", Permissions.ToggleFlag));
    }

    [Fact]
    public void CanGrant_CombinesTagAlternativesAcrossMatchingAllows()
    {
        const string scope = "project/p:env/e:flag/*;";
        PolicyStatement Allow(string tags) =>
            Statement(ResourceTypes.FeatureFlag, EffectType.Allow, [Permissions.ToggleFlag], [scope + tags]);

        var a = Allow("team-a");
        var b = Allow("team-b");
        var token = Allow("team-a,team-b");

        Assert.True(PolicyHelper.CanGrant([a, b], [token]));
        Assert.False(PolicyHelper.CanGrant([a], [token]));

        var deny = Statement(ResourceTypes.FeatureFlag, EffectType.Deny, [Permissions.ToggleFlag], [scope + "team-b"]);
        Assert.False(PolicyHelper.CanGrant([a, b, deny], [token]));
    }

    [Theory]
    [InlineData("env/dev", Permissions.DeleteEnv, true)]
    [InlineData("env/prod", Permissions.DeleteEnv, false)]
    [InlineData("env/*", Permissions.DeleteEnv, false)]
    [InlineData("env/*", Permissions.CanAccessEnv, true)]
    [InlineData("env/*", "*", false)]
    [InlineData("env/prod;team-a", Permissions.DeleteEnv, false)]
    public void CanGrant_DenyOverridesOwner(string resource, string action, bool expected)
    {
        var owner = Statement(ResourceTypes.All, EffectType.Allow, [], []);
        var deny = Statement(ResourceTypes.Env, EffectType.Deny, [Permissions.DeleteEnv], ["env/prod;protected"]);
        var token = Statement(ResourceTypes.Env, EffectType.Allow, [action], [resource]);

        Assert.Equal(expected, PolicyHelper.CanGrant([owner, deny], [token]));
    }

    [Fact]
    public void CanGrant_AllResourceTypeRequiresUnrestrictedAccess()
    {
        var owner = Statement(ResourceTypes.All, EffectType.Allow, [], []);
        var deny = Statement(ResourceTypes.Env, EffectType.Deny, ["*"], ["project/foo:env/prod"]);

        Assert.True(PolicyHelper.CanGrant([owner], [owner]));
        Assert.False(PolicyHelper.CanGrant([owner, deny], [owner]));
    }

    [Fact]
    public void CanGrant_ChecksEveryActionAndResourceAcrossStatements()
    {
        var read = Statement(ResourceTypes.Env, EffectType.Allow, [Permissions.CanAccessEnv], ["project/*"]);
        var delete = Statement(ResourceTypes.Env, EffectType.Allow, [Permissions.DeleteEnv], ["project/a"]);
        var token = Statement(ResourceTypes.Env, EffectType.Allow,
            [Permissions.CanAccessEnv, Permissions.DeleteEnv], ["project/a:env/dev"]);

        Assert.True(PolicyHelper.CanGrant([read, delete], [token]));

        token.Resources.Add("project/b:env/dev");
        Assert.False(PolicyHelper.CanGrant([read, delete], [token]));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \t\r\n")]
    public void IsAllowed_BlankResourceDeniedEvenWithOwnerGrant(string? resourceRn)
    {
        var owner = Statement(ResourceTypes.All, EffectType.Allow, ["*"], ["*"]);

        Assert.False(PolicyHelper.IsAllowed([owner], resourceRn!, Permissions.ViewEnvSecret));
    }

    [Fact]
    public void IsMatch_WildcardActionAndResource_MatchesConcreteCheck()
    {
        var statement = Statement(
            ResourceTypes.Env,
            EffectType.Allow,
            ["*"],
            ["project/prod:env/*"]);

        var matched = PolicyHelper.IsMatch(statement, "project/prod:env/dev", Permissions.DeleteEnv);

        Assert.True(matched);
    }

    [Fact]
    public void IsAllowed_MatchingDenyOverridesAllow()
    {
        var allow = Statement(
            ResourceTypes.Env,
            EffectType.Allow,
            ["*"],
            ["project/prod:env/*"]);
        var deny = Statement(
            ResourceTypes.Env,
            EffectType.Deny,
            [Permissions.DeleteEnv],
            ["project/prod:env/dev"]);

        var granted = PolicyHelper.IsAllowed(
            [allow, deny],
            "project/prod:env/dev",
            Permissions.DeleteEnv);

        Assert.False(granted);
    }

    [Fact]
    public void IsMatch_AllResourceType_PreservesExistingAuthorizationSemantics()
    {
        var statement = Statement(ResourceTypes.All, EffectType.Allow, [], []);

        var matched = PolicyHelper.IsMatch(statement, "project/prod:env/dev", Permissions.DeleteEnv);

        Assert.True(matched);
    }

    private static PolicyStatement Statement(
        string resourceType,
        string effect,
        ICollection<string> actions,
        ICollection<string> resources) => new()
    {
        Id = Guid.NewGuid().ToString(),
        ResourceType = resourceType,
        Effect = effect,
        Actions = actions,
        Resources = resources
    };
}
