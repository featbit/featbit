using System.Security.Cryptography;

namespace Domain.Users;

public static class PasswordGenerator
{
    public static string New() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(12));
}
