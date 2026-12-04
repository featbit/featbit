using Domain.Users;

namespace Application.Users;

public class UserVm
{
    public Guid Id { get; set; }

    public string Name { get; set; }

    public string Email { get; set; }

    public UserVm()
    {
    }

    public UserVm(User user)
    {
        Id = user.Id;
        Name = user.Name;
        Email = user.Email;
    }
}