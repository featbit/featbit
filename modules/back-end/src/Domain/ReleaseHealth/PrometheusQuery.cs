namespace Domain.ReleaseHealth;

public class PrometheusQuery
{
    /// <summary>
    /// The PromQL query. It must return a single time series.
    /// </summary>
    public string Promql { get; set; }

    /// <summary>
    /// Always "range", set by the server.
    /// </summary>
    public string QueryMode { get; set; }

    /// <summary>
    /// The time between two points: "1m", "5m" or "15m". It is independent of how often the source is queried.
    /// </summary>
    public string Step { get; set; }

    public bool IsValid() => !string.IsNullOrWhiteSpace(Promql) && Step is "1m" or "5m" or "15m";
}
