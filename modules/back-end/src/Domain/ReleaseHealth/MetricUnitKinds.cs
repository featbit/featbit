namespace Domain.ReleaseHealth;

public class MetricUnitKinds
{
    public const string Count = "count";

    public const string Percent = "percent";

    public const string Ratio = "ratio";

    public const string Duration = "duration";

    public const string Data = "data";

    public const string Rate = "rate";

    public static readonly string[] All = { Count, Percent, Ratio, Duration, Data, Rate };

    public static bool IsDefined(string kind)
    {
        return All.Contains(kind);
    }
}
