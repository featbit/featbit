namespace Domain.ReleaseHealth;

public class PrometheusQuery
{
    public const string RangeMode = "range";

    public const int MaxPromqlLength = 4096;

    /// <summary>
    /// The allowed steps, the time between two returned points.
    /// </summary>
    public static readonly Dictionary<string, TimeSpan> Steps = new()
    {
        { "1m", TimeSpan.FromMinutes(1) },
        { "5m", TimeSpan.FromMinutes(5) },
        { "15m", TimeSpan.FromMinutes(15) }
    };

    /// <summary>
    /// The allowed sync intervals, how often FeatBit runs the query.
    /// </summary>
    public static readonly string[] SyncIntervals = ["1m", "5m"];

    /// <summary>
    /// A read-only PromQL query that returns the final value as one series, e.g. a ratio already multiplied by 100.
    /// </summary>
    public string Promql { get; set; }

    /// <summary>
    /// Always "range", set by the server: queries run as query_range.
    /// </summary>
    public string QueryMode { get; set; }

    /// <summary>
    /// "1m", "5m" or "15m".
    /// </summary>
    public string Step { get; set; }

    /// <summary>
    /// "1m" or "5m".
    /// </summary>
    public string SyncInterval { get; set; }

    public bool IsValid()
    {
        return !string.IsNullOrWhiteSpace(Promql) &&
               Promql.Length <= MaxPromqlLength &&
               Step != null && Steps.ContainsKey(Step) &&
               SyncIntervals.Contains(SyncInterval);
    }

    public bool IsSameAs(PrometheusQuery other)
    {
        return other != null && Promql == other.Promql && Step == other.Step && SyncInterval == other.SyncInterval;
    }

    public void Normalize()
    {
        QueryMode = RangeMode;
    }
}
