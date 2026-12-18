namespace Domain.ReleaseHealth;

public class MetricCategories
{
    public const string Impact = "impact";

    public const string Quality = "quality";

    public const string Reliability = "reliability";

    public static readonly string[] All = { Impact, Quality, Reliability };

    public static bool IsDefined(string category)
    {
        return All.Contains(category);
    }
}
