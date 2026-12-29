namespace Domain.ReleaseHealth;

/// <summary>
/// Why a rule could not be checked, besides the failure reason of the metric's latest query.
/// </summary>
public static class CheckReasons
{
    /// <summary>
    /// The metric version in use doesn't accept the threshold as a value.
    /// </summary>
    public const string ThresholdOutOfRange = nameof(ThresholdOutOfRange);

    /// <summary>
    /// The metric was resumed less than one window ago.
    /// </summary>
    public const string Collecting = nameof(Collecting);

    public const string NoData = nameof(NoData);
}
