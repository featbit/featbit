using Domain.Groups;

namespace Application.Groups;

public class GroupVm
{
    public string Id { get; set; }

    public string Name { get; set; }

    public string Description { get; set; }

    public DateTime? UpdatedAt { get; set; }

    public GroupVm()
    {
    }

    public GroupVm(Group group)
    {
        Id = group.Id.ToString();
        Name = group.Name;
        Description = group.Description;
        UpdatedAt = group.UpdatedAt;
    }
}