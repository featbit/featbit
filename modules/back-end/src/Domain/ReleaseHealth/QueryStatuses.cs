namespace Domain.ReleaseHealth;

public class QueryStatuses
{
    public const string NotQueried = "not-queried";
    public const string Querying = "querying";
    public const string Succeeded = "succeeded";
    public const string Failed = "failed";

    public static readonly string[] All = [NotQueried, Querying, Succeeded, Failed];

    public static bool IsDefined(string status) => All.Contains(status);
}
