using Application.Users;
using Domain.AccessTokens;
using Domain.Policies;

namespace Application.AccessTokens;

public class AccessTokenVm
{
    public Guid Id { get; set; }

    public string Name { get; set; }

    public string Type { get; set; }

    public string Status { get; set; }

    public string Token { get; set; }

    public IEnumerable<PolicyStatement> Permissions { get; set; }

    public DateTime? LastUsedAt { get; set; }

    public UserVm Creator { get; set; }

    public AccessTokenVm()
    {
    }

    public AccessTokenVm(AccessToken accessToken)
    {
        Id = accessToken.Id;
        Name = accessToken.Name;
        Type = accessToken.Type;
        Status = accessToken.Status;
        Token = accessToken.Token == null ? null : $"{accessToken.Token[..15]}**************";
        Permissions = accessToken.Permissions ?? [];
        LastUsedAt = accessToken.LastUsedAt;
    }
}
