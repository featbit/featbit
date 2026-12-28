using Domain.Members;

namespace Application.Members;

public class MemberVm
{
    public string Id { get; set; }

    public string Email { get; set; }

    public string Origin { get; set; }

    public string Name { get; set; }

    public string InvitorId { get; set; }

    public IEnumerable<MemberGroupVm> Groups { get; set; }

    public MemberVm()
    {
    }

    public MemberVm(Member member)
    {
        Id = member.Id.ToString();
        Email = member.Email;
        Origin = member.Origin;
        Name = member.Name;
        InvitorId = member.InvitorId?.ToString();

        Groups = member.Groups == null
            ? []
            : member.Groups.Select(group => group == null ? null : new MemberGroupVm(group)).ToArray();
    }
}
