using Domain.Members;

namespace Application.Members;

public class MemberGroupVm
{
    public string Id { get; set; }

    public string Name { get; set; }

    public string Description { get; set; }

    public string MemberId { get; set; }

    public bool IsGroupMember { get; set; }

    public MemberGroupVm()
    {
    }

    public MemberGroupVm(MemberGroup group)
    {
        Id = group.Id.ToString();
        Name = group.Name;
        Description = group.Description;
        MemberId = group.MemberId.ToString();
        IsGroupMember = group.IsGroupMember;
    }
}