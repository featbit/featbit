namespace Domain.ReleaseHealth;

/// <summary>
/// The state of the last scheduled query that used a source binding revision.
/// </summary>
public class QueryStatuses
{
    public const string NotQueried = "not_queried";

    public const string Querying = "querying";

    public const string Succeeded = "succeeded";

    public const string Failed = "failed";

    public static readonly string[] All = { NotQueried, Querying, Succeeded, Failed };

    public static bool IsDefined(string status)
    {
        return All.Contains(status);
    }
}
