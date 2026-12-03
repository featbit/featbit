using Domain.Projects;

namespace Application.Projects;

public class ProjectVm
{
    public string Id { get; set; }

    public string Name { get; set; }

    public ProjectVm()
    {
    }

    public ProjectVm(Project project)
    {
        Id = project.Id.ToString();
        Name = project.Name;
    }
}