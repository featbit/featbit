using Environment = Domain.Environments.Environment;

namespace Domain.Projects;

public class ProjectWithEnvs
{
    public Guid Id { get; set; }

    public string Name { get; set; }

    public string Key { get; set; }

    public IEnumerable<Environment> Environments { get; set; }

    public void SortEnvironments()
    {
        // OrderBy is stable, so environments with the same creation time keep their current order
        Environments = Environments.OrderBy(x => x.CreatedAt).ToArray();
    }
}