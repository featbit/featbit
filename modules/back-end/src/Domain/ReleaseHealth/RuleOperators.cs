namespace Domain.ReleaseHealth;

/// <summary>
/// How a rule compares the value of its window with the threshold. The rule is breached when the comparison is true.
/// </summary>
public class RuleOperators
{
    public const string GreaterThan = ">";

    public const string GreaterThanOrEqual = ">=";

    public const string LessThan = "<";

    public const string LessThanOrEqual = "<=";

    public static readonly string[] All = { GreaterThan, GreaterThanOrEqual, LessThan, LessThanOrEqual };

    public static bool IsDefined(string @operator)
    {
        return All.Contains(@operator);
    }
}
