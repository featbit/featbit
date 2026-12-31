using Domain.ReleaseHealth;

namespace Application.ReleaseHealth;

/// <summary>
/// The result of running a binding's query once over the last hour.
/// </summary>
public class PreviewResult
{
    public static readonly TimeSpan Range = TimeSpan.FromHours(1);

    /// <summary>
    /// Whether the query ran and every point fits the metric's current result contract. A query that returns no data
    /// succeeds with no points.
    /// </summary>
    public bool Success { get; set; }

    /// <summary>
    /// Why the preview failed: one of the reasons of a failed connection test, "QueryInvalid", "NotSingleSeries",
    /// "NonNumericValue", "NonFiniteValue" or "ValueOutOfRange". Null when it succeeded.
    /// </summary>
    public string Reason { get; set; }

    /// <summary>
    /// The points of the single series, oldest first. Empty unless it succeeded or a value is out of range.
    /// </summary>
    public List<MetricPoint> Points { get; set; } = [];

    public static PreviewResult Ok(List<MetricPoint> points) => new() { Success = true, Points = points };

    public static PreviewResult Failed(string reason) => new() { Success = false, Reason = reason };

    /// <summary>
    /// Checks every point of a successful query against a result contract.
    /// </summary>
    public PreviewResult CheckAgainst(MetricResultContract contract)
    {
        // a response can't carry NaN or Infinity
        if (Points.Any(x => !double.IsFinite(x.Value)))
        {
            return Failed(PreviewReasons.NonFiniteValue);
        }

        return Points.All(x => contract.Accepts(x.Value))
            ? this
            : new PreviewResult { Success = false, Reason = PreviewReasons.ValueOutOfRange, Points = Points };
    }
}

/// <summary>
/// The reasons a preview fails besides those of the connection test. Like them, they never include provider errors.
/// </summary>
public static class PreviewReasons
{
    /// <summary>
    /// The provider rejected the query, e.g. because of a syntax error.
    /// </summary>
    public const string QueryInvalid = nameof(QueryInvalid);

    /// <summary>
    /// The query returned more than one series, or a result that isn't a time series.
    /// </summary>
    public const string NotSingleSeries = nameof(NotSingleSeries);

    public const string NonNumericValue = nameof(NonNumericValue);

    /// <summary>
    /// A value is NaN or Infinity.
    /// </summary>
    public const string NonFiniteValue = nameof(NonFiniteValue);

    /// <summary>
    /// A value is outside the contract's minimum and maximum, or the unit's own range.
    /// </summary>
    public const string ValueOutOfRange = nameof(ValueOutOfRange);
}
