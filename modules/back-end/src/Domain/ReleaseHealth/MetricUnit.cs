namespace Domain.ReleaseHealth;

/// <summary>
/// The canonical unit of a metric's values. Providers convert to it in their query; FeatBit never converts.
/// </summary>
public class MetricUnit
{
    public static readonly string[] RateNumerators = ["events", "requests", "errors", "operations", "items", "bytes"];

    public static readonly string[] RatePeriods = ["second", "minute", "hour"];

    /// <summary>
    /// "count", "percent", "ratio", "duration", "data" or "rate".
    /// </summary>
    public string Kind { get; set; }

    /// <summary>
    /// Set by the server: "zero_to_one_hundred" for percent and "zero_to_one" for ratio.
    /// </summary>
    public string Scale { get; set; }

    /// <summary>
    /// Set by the server: "millisecond" for duration and "byte" for data.
    /// </summary>
    public string Base { get; set; }

    /// <summary>
    /// What a rate counts: "events", "requests", "errors", "operations", "items" or "bytes". Only for rate.
    /// </summary>
    public string Numerator { get; set; }

    /// <summary>
    /// The time a rate is per: "second", "minute" or "hour". Only for rate.
    /// </summary>
    public string Per { get; set; }

    public bool IsValid()
    {
        return Kind == MetricUnitKinds.Rate
            ? RateNumerators.Contains(Numerator) && RatePeriods.Contains(Per)
            : MetricUnitKinds.IsDefined(Kind) && Numerator == null && Per == null;
    }

    /// <summary>
    /// The range every value in this unit must be in, whatever the constraints say.
    /// </summary>
    public (double Lowest, double Highest) Range()
    {
        return Kind switch
        {
            MetricUnitKinds.Percent => (0, 100),
            MetricUnitKinds.Ratio => (0, 1),
            _ => (0, double.MaxValue)
        };
    }

    /// <summary>
    /// The unit to show next to a value, e.g. "%", "ms" or "requests/s".
    /// </summary>
    public string GetLabel()
    {
        return Kind switch
        {
            MetricUnitKinds.Percent => "%",
            MetricUnitKinds.Duration => "ms",
            MetricUnitKinds.Data => "B",
            MetricUnitKinds.Rate => $"{Numerator}/{(Per == "minute" ? "min" : Per[..1])}",
            _ => Kind
        };
    }

    public bool IsSameAs(MetricUnit other)
    {
        return Kind == other.Kind && Numerator == other.Numerator && Per == other.Per;
    }

    public void Normalize()
    {
        Scale = Kind switch
        {
            MetricUnitKinds.Percent => "zero_to_one_hundred",
            MetricUnitKinds.Ratio => "zero_to_one",
            _ => null
        };
        Base = Kind switch
        {
            MetricUnitKinds.Duration => "millisecond",
            MetricUnitKinds.Data => "byte",
            _ => null
        };
    }
}
