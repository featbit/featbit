namespace Domain.ReleaseHealth;

public class AzureMonitorQuery
{
    /// <summary>
    /// The Log Analytics query, including any time bucketing.
    /// </summary>
    public string Kql { get; set; }

    public bool IsValid() => !string.IsNullOrWhiteSpace(Kql);
}
