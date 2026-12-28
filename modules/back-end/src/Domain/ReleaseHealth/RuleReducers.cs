namespace Domain.ReleaseHealth;

/// <summary>
/// How the points of a rule's window become the one value that is compared with the threshold.
/// </summary>
public class RuleReducers
{
    public const string Latest = "latest";

    public const string Average = "average";

    public const string Minimum = "minimum";

    public const string Maximum = "maximum";

    public static readonly string[] All = { Latest, Average, Minimum, Maximum };

    public static bool IsDefined(string reducer)
    {
        return All.Contains(reducer);
    }
}
