namespace Domain.ReleaseHealth;

/// <summary>
/// An alert rule of a <see cref="FlagMetricMapping"/>, stored inside the mapping. Each rule is checked on its own and has
/// its own alerts.
/// </summary>
public class GuardRule
{
    /// <summary>
    /// Made by the server. Send it back to keep the rule. A rule without the id of one of the mapping's rules is new.
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// The display name of the rule, at most 80 characters.
    /// </summary>
    public string Name { get; set; }

    /// <summary>
    /// The level of the rule's alerts: "warning" or "critical".
    /// </summary>
    public string Severity { get; set; }

    /// <summary>
    /// ">", ">=", "&lt;" or "&lt;=".
    /// </summary>
    public string Operator { get; set; }

    /// <summary>
    /// In the unit of the metric version the environment uses. Null only in a request that leaves it out, which is
    /// invalid.
    /// </summary>
    public double? Threshold { get; set; }

    /// <summary>
    /// "latest", "average", "minimum" or "maximum".
    /// </summary>
    public string Reducer { get; set; }

    /// <summary>
    /// The length of the window, from 1 to 60.
    /// </summary>
    public int LookbackMinutes { get; set; }

    /// <summary>
    /// How long the rule must be breached before an alert is triggered, from 0 to 60.
    /// </summary>
    public int SustainMinutes { get; set; }

    /// <summary>
    /// How long the rule must not be breached before its alert recovers, from 0 to 60.
    /// </summary>
    public int RecoveryMinutes { get; set; }

    /// <summary>
    /// How old a point must be to count, from 0 to 60, for sources whose latest points can still change.
    /// </summary>
    public int DataDelayMinutes { get; set; }

    /// <summary>
    /// The webhook that receives the rule's alerts.
    /// </summary>
    public Guid WebhookId { get; set; }

    public bool IsValid()
    {
        return !string.IsNullOrWhiteSpace(Name) && Name.Length <= 80 &&
               RuleSeverities.IsDefined(Severity) &&
               RuleOperators.IsDefined(Operator) &&
               Threshold.HasValue && double.IsFinite(Threshold.Value) &&
               RuleReducers.IsDefined(Reducer) &&
               LookbackMinutes is >= 1 and <= 60 &&
               SustainMinutes is >= 0 and <= 60 &&
               RecoveryMinutes is >= 0 and <= 60 &&
               DataDelayMinutes is >= 0 and <= 60 &&
               WebhookId != Guid.Empty;
    }

    /// <summary>
    /// Checks one window. It ends at the newest point that was at least the data delay old when the metric was queried,
    /// and starts one lookback earlier. Both ends are included.
    /// </summary>
    /// <param name="points">The points of the current binding, oldest first.</param>
    /// <param name="queriedAt">When the metric was last queried.</param>
    /// <param name="contract">The contract of the metric version in use.</param>
    /// <param name="resumedAt">When the metric was last resumed. The window can't start earlier.</param>
    public RuleResult Check(
        List<MetricPoint> points, DateTime queriedAt, MetricResultContract contract, DateTime resumedAt)
    {
        if (!contract.Accepts(Threshold!.Value))
        {
            return new RuleResult(Id, CheckReasons.ThresholdOutOfRange);
        }

        var latestEnd = queriedAt.AddMinutes(-DataDelayMinutes);
        var newest = points.LastOrDefault(x => x.Timestamp <= latestEnd);
        var hasData = newest != null && newest.Timestamp >= latestEnd.AddMinutes(-LookbackMinutes);

        var windowEnd = hasData ? newest.Timestamp : latestEnd;
        var windowStart = windowEnd.AddMinutes(-LookbackMinutes);
        if (windowStart < resumedAt)
        {
            return new RuleResult(Id, CheckReasons.Collecting);
        }

        if (!hasData)
        {
            return new RuleResult(Id, CheckReasons.NoData);
        }

        var values = GetWindow(points, windowEnd);
        var value = Reduce(values);

        return new RuleResult(Id, null)
        {
            Value = value,
            IsBreached = IsBreachedBy(value),
            WindowStart = windowStart,
            WindowEnd = windowEnd,
            PointCount = values.Count
        };
    }

    /// <summary>
    /// Returns true if the result stayed the same long enough to open or close an alert. That is the sustain time if
    /// the rule is breached, or the recovery time if it is not. The time ends at the newest data point, so time without
    /// new data does not count. If there is a gap longer than the lookback, only the time after the gap counts.
    /// </summary>
    /// <param name="result">A result of <see cref="Check"/> for the same points. It must have a value.</param>
    /// <param name="points">The points of the current binding, oldest first.</param>
    /// <param name="resumedAt">When the metric was last resumed. Earlier data does not count.</param>
    public bool HasLasted(RuleResult result, List<MetricPoint> points, DateTime resumedAt)
    {
        var since = result.WindowEnd!.Value;
        var target = since.AddMinutes(result.IsBreached!.Value ? -SustainMinutes : -RecoveryMinutes);

        foreach (var end in points.Select(x => x.Timestamp).Where(x => x < result.WindowEnd).Reverse())
        {
            if (since <= target ||
                since > end.AddMinutes(LookbackMinutes) ||
                end.AddMinutes(-LookbackMinutes) < resumedAt ||
                IsBreachedBy(Reduce(GetWindow(points, end))) != result.IsBreached)
            {
                break;
            }

            since = end;
        }

        return since <= target;
    }

    private List<double> GetWindow(List<MetricPoint> points, DateTime end)
    {
        var start = end.AddMinutes(-LookbackMinutes);
        return points.Where(x => x.Timestamp >= start && x.Timestamp <= end).Select(x => x.Value).ToList();
    }

    private double Reduce(List<double> values) => Reducer switch
    {
        RuleReducers.Latest => values[^1],
        RuleReducers.Average => values.Average(),
        RuleReducers.Minimum => values.Min(),
        _ => values.Max()
    };

    private bool IsBreachedBy(double value) => Operator switch
    {
        RuleOperators.GreaterThan => value > Threshold,
        RuleOperators.GreaterThanOrEqual => value >= Threshold,
        RuleOperators.LessThan => value < Threshold,
        _ => value <= Threshold
    };
}
