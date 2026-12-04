using Domain.Members;

namespace Application.Members;

public class MemberVm
{
    public string Id { get; set; }

    public string Email { get; set; }

    public string Name { get; set; }

    public string InvitorId { get; set; }

    public string InitialPassword { get; set; }

    public IEnumerable<MemberGroupVm> Groups { get; set; }

    public MemberVm()
    {
    }

    public MemberVm(Member member)
    {
        Id = member.Id.ToString();
        Email = member.Email;
        Name = member.Name;
        InvitorId = member.InvitorId?.ToString();
        InitialPassword = member.InitialPassword;

        Groups = member.Groups == null
            ? []
            : member.Groups.Select(group => group == null ? null : new MemberGroupVm(group)).ToArray();
    }
}
