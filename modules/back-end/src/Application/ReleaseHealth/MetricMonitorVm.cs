namespace Application.ReleaseHealth;

public class MetricMonitorVm
{
    /// <summary>
    /// True until someone resumes the metric for the first time, also when the environment has no source binding.
    /// </summary>
    public bool IsPaused { get; set; }

    /// <summary>
    /// How many flags use the metric in the environment. Pausing affects all of them.
    /// </summary>
    public long FlagCount { get; set; }

    /// <summary>
    /// The number of the metric version the environment uses, which can be older than the metric's current version. Null
    /// when the environment has no source binding.
    /// </summary>
    public int? MetricVersion { get; set; }

    /// <summary>
    /// The latest binding of that version, or null.
    /// </summary>
    public SourceBindingVm SourceBinding { get; set; }
}
