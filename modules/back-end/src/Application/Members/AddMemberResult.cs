#nullable enable

namespace Application.Members;

public class AddMemberResult
{
    /// <summary>
    /// The initial password, returned only when this request creates a new account.
    /// </summary>
    public string? InitialPassword { get; init; }
}
