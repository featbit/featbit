namespace Domain.ReleaseHealth;

/// <summary>
/// The result a metric version accepts: a single numeric time series whose values have the given measurement kind and
/// unit. Provider queries compute the final value; this contract only describes it.
/// </summary>
public class MetricResultContract
{
    public const string NumericTimeSeries = "numeric_time_series";

    public const string Single = "single";

    /// <summary>
    /// The supported units of each measurement kind.
    /// </summary>
    private static readonly Dictionary<string, string[]> Profiles = new()
    {
        {
            MeasurementKinds.Gauge,
            [MetricUnitKinds.Count, MetricUnitKinds.Percent, MetricUnitKinds.Ratio, MetricUnitKinds.Duration, MetricUnitKinds.Data]
        },
        { MeasurementKinds.Count, [MetricUnitKinds.Count] },
        { MeasurementKinds.Ratio, [MetricUnitKinds.Percent, MetricUnitKinds.Ratio] },
        { MeasurementKinds.Rate, [MetricUnitKinds.Rate] }
    };

    /// <summary>
    /// Always 1, set by the server.
    /// </summary>
    public int SchemaVersion { get; set; }

    /// <summary>
    /// Always "numeric_time_series", set by the server.
    /// </summary>
    public string ResultKind { get; set; }

    /// <summary>
    /// Always "single", set by the server: a query returns one series.
    /// </summary>
    public string Cardinality { get; set; }

    /// <summary>
    /// "gauge", "count", "ratio" or "rate".
    /// </summary>
    public string MeasurementKind { get; set; }

    /// <summary>
    /// The unit of the values. A count is in "count", a ratio in "percent" or "ratio", a rate in "rate", and a gauge in
    /// any unit except "rate".
    /// </summary>
    public MetricUnit Unit { get; set; }

    /// <summary>
    /// The lowest and highest valid value. Optional.
    /// </summary>
    public MetricConstraints Constraints { get; set; }

    /// <summary>
    /// Whether the unit is one the measurement kind supports, with the fields its kind needs.
    /// </summary>
    public bool HasSupportedUnit()
    {
        return MeasurementKind != null &&
               Profiles.TryGetValue(MeasurementKind, out var units) &&
               Unit != null &&
               units.Contains(Unit.Kind) &&
               Unit.IsValid();
    }

    /// <summary>
    /// Whether the minimum and maximum, if set, are finite, in order and within the unit's own range. Call it only
    /// when <see cref="HasSupportedUnit"/> is true.
    /// </summary>
    public bool HasValidConstraints()
    {
        var minimum = Constraints?.Minimum;
        var maximum = Constraints?.Maximum;
        var (lowest, highest) = Unit.Range();

        return IsInRange(minimum) && IsInRange(maximum) && (minimum == null || maximum == null || minimum <= maximum);

        bool IsInRange(double? value) =>
            value == null || (double.IsFinite(value.Value) && value >= lowest && value <= highest);
    }

    /// <summary>
    /// Whether a value is finite and within both the unit's own range and the constraints.
    /// </summary>
    public bool Accepts(double value)
    {
        var (lowest, highest) = Unit.Range();

        return double.IsFinite(value) &&
               value >= Math.Max(lowest, Constraints?.Minimum ?? lowest) &&
               value <= Math.Min(highest, Constraints?.Maximum ?? highest);
    }

    /// <summary>
    /// Whether the contract accepts the same results as another one.
    /// </summary>
    public bool IsSameAs(MetricResultContract other)
    {
        return MeasurementKind == other.MeasurementKind &&
               Unit.IsSameAs(other.Unit) &&
               Constraints?.Minimum == other.Constraints?.Minimum &&
               Constraints?.Maximum == other.Constraints?.Maximum;
    }

    /// <summary>
    /// Sets the fields that are fixed in this version of the contract, whatever the client sent.
    /// </summary>
    public MetricResultContract Normalize()
    {
        SchemaVersion = 1;
        ResultKind = NumericTimeSeries;
        Cardinality = Single;
        Unit.Normalize();
        Constraints = new MetricConstraints
        {
            Minimum = Constraints?.Minimum,
            Maximum = Constraints?.Maximum,
            AllowNaN = false,
            AllowInfinity = false
        };

        return this;
    }
}

public class MetricConstraints
{
    /// <summary>
    /// The lowest valid value, or null for the unit's own lowest value.
    /// </summary>
    public double? Minimum { get; set; }

    /// <summary>
    /// The highest valid value, or null for the unit's own highest value.
    /// </summary>
    public double? Maximum { get; set; }

    /// <summary>
    /// Always false, set by the server.
    /// </summary>
    public bool AllowNaN { get; set; }

    /// <summary>
    /// Always false, set by the server.
    /// </summary>
    public bool AllowInfinity { get; set; }
}
