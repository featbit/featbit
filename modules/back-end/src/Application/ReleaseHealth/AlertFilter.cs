using Application.Bases.Models;

namespace Application.ReleaseHealth;

public class AlertFilter : PagedRequest
{
    /// <summary>
    /// Only return alerts of this release metric.
    /// </summary>
    public Guid? MetricId { get; set; }

    /// <summary>
    /// Only return alerts that were still open at or after this time, in unix milliseconds.
    /// </summary>
    public long? From { get; set; }

    /// <summary>
    /// Only return alerts that opened at or before this time, in unix milliseconds.
    /// </summary>
    public long? To { get; set; }
}
