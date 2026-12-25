namespace Application.ReleaseHealth;

public class MetricPointFilter
{
    /// <summary>
    /// Required. The inclusive start of the time range, in unix milliseconds.
    /// </summary>
    public long? From { get; set; }

    /// <summary>
    /// Required. The inclusive end of the time range, in unix milliseconds. At most 7 days after from.
    /// </summary>
    public long? To { get; set; }
}
