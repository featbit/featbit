namespace Domain.ReleaseHealth;

public class RuleSeverities
{
    public const string Warning = "warning";

    public const string Critical = "critical";

    public static readonly string[] All = { Warning, Critical };

    public static bool IsDefined(string severity)
    {
        return All.Contains(severity);
    }
}
