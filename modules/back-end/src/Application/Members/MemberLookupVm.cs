using Domain.Members;

namespace Application.Members;

public class MemberLookupVm
{
    public string Id { get; set; }

    public string Name { get; set; }

    public string Email { get; set; }

    public MemberLookupVm()
    {
    }

    public MemberLookupVm(Member member)
    {
        Id = member.Id.ToString();
        Name = member.Name;
        Email = member.Email;
    }
}
