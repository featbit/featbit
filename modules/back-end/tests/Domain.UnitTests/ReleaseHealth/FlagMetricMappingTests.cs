using Domain.ReleaseHealth;

namespace Domain.UnitTests.ReleaseHealth;

public class FlagMetricMappingTests
{
    private static FlagMetricMapping Mapping(params GuardRule[] rules) =>
        new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), [..rules]);

    [Fact]
    public void Create_IgnoresTheIdsOfTheRequest()
    {
        var id = Guid.NewGuid();

        var mapping = Mapping(new GuardRule { Id = id }, new GuardRule());

        Assert.DoesNotContain(mapping.Rules, x => x.Id == id || x.Id == Guid.Empty);
        Assert.Equal(2, mapping.Rules.Select(x => x.Id).Distinct().Count());
    }

    [Fact]
    public void UpdateRules_KeepsOnlyTheIdsOfItsOwnRules()
    {
        var mapping = Mapping(new GuardRule { Name = "kept" }, new GuardRule { Name = "removed" });
        var keptId = mapping.Rules[0].Id;
        var unknownId = Guid.NewGuid();
        mapping.UpdatedAt = DateTime.MinValue;
        mapping.RuleResults = [new RuleResult(keptId, null)];

        mapping.UpdateRules(
        [
            new GuardRule { Id = keptId, Name = "renamed" },
            new GuardRule { Id = keptId, Name = "repeated id" },
            new GuardRule { Id = unknownId, Name = "unknown id" }
        ]);

        Assert.Equal(["renamed", "repeated id", "unknown id"], mapping.Rules.Select(x => x.Name));
        Assert.Equal(keptId, mapping.Rules[0].Id);
        Assert.Equal(3, mapping.Rules.Select(x => x.Id).Distinct().Count());
        Assert.DoesNotContain(mapping.Rules, x => x.Id == unknownId);
        Assert.NotEqual(DateTime.MinValue, mapping.UpdatedAt);
        // a result of the old rules would be wrong for the new ones
        Assert.Empty(mapping.RuleResults);
    }
}
