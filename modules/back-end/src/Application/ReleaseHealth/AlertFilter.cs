using Application.Bases.Models;

namespace Application.ReleaseHealth;

public class AlertFilter : PagedRequest
{
    public Guid? MetricId { get; set; }

    /// <summary>
    /// The start of the time range, in unix milliseconds. Alerts that recovered earlier are left out.
    /// </summary>
    public long? From { get; set; }

    /// <summary>
    /// The end of the time range, in unix milliseconds. Alerts that were triggered later are left out.
    /// </summary>
    public long? To { get; set; }
}
