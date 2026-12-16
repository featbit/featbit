namespace Domain.ReleaseHealth;

/// <summary>
/// What a metric's final value is. It describes the value; the provider query computes it.
/// </summary>
public class MeasurementKinds
{
    public const string Gauge = "gauge";

    public const string Count = "count";

    public const string Ratio = "ratio";

    public const string Rate = "rate";

    public static readonly string[] All = { Gauge, Count, Ratio, Rate };

    public static bool IsDefined(string kind)
    {
        return All.Contains(kind);
    }
}
