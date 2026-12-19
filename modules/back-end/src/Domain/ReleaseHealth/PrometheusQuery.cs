namespace Domain.ReleaseHealth;

public class PrometheusQuery
{
    public string Promql { get; set; }

    /// <summary>
    /// Always "range", set by the server.
    /// </summary>
    public string QueryMode { get; set; }

    /// <summary>
    /// The resolution of the returned points, independent of how often the worker queries the source.
    /// </summary>
    public string Step { get; set; }

    public bool IsValid() => !string.IsNullOrWhiteSpace(Promql) && Step is "1m" or "5m" or "15m";
}
