using Domain.Environments;
using Environment = Domain.Environments.Environment;

namespace Application.Environments;

public class EnvironmentVm
{
    public string Id { get; set; }

    public string Name { get; set; }

    public string Description { get; set; }

    public ICollection<Secret> Secrets { get; set; }

    public EnvironmentSettings Settings { get; set; }

    public EnvironmentVm()
    {
    }

    public EnvironmentVm(Environment environment)
    {
        Id = environment.Id.ToString();
        Name = environment.Name;
        Description = environment.Description;
        Secrets = environment.Secrets ?? [];
        Settings = environment.Settings;
    }
}