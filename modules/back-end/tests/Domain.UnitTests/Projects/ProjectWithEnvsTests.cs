using Domain.Projects;
using Environment = Domain.Environments.Environment;

namespace Domain.UnitTests.Projects;

public class ProjectWithEnvsTests
{
    private static readonly DateTime Now = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    private static Environment NewEnv(string key, DateTime createdAt) =>
        new(Guid.NewGuid(), key, key) { CreatedAt = createdAt };

    [Fact]
    public void SortEnvironments_DifferentCreationTimes_OrdersOldestFirst()
    {
        var project = new ProjectWithEnvs
        {
            Environments = [NewEnv("newest", Now), NewEnv("oldest", Now.AddDays(-2)), NewEnv("middle", Now.AddDays(-1))]
        };

        project.SortEnvironments();

        Assert.Equal(["oldest", "middle", "newest"], project.Environments.Select(x => x.Key));
    }

    [Fact]
    public void SortEnvironments_SameCreationTime_KeepsCurrentOrder()
    {
        var project = new ProjectWithEnvs
        {
            Environments = [NewEnv("prod", Now), NewEnv("dev", Now)]
        };

        project.SortEnvironments();

        Assert.Equal(["prod", "dev"], project.Environments.Select(x => x.Key));
    }
}
