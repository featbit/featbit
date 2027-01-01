using Domain.ReleaseHealth;

namespace Application.ReleaseHealth;

public class SourceBindingVm
{
    public Guid Id { get; set; }
    public Guid EnvId { get; set; }
    public Guid MetricId { get; set; }
    public Guid MetricVersionId { get; set; }
    public Guid MetricSourceId { get; set; }
    public QueryConfiguration QueryConfiguration { get; set; }
    public DateTime CreatedAt { get; set; }
    public int Revision { get; set; }
    public bool IsCurrent { get; set; }
    /// <summary>
    /// The status of the latest query: "not-queried", "querying", "succeeded" or "failed".
    /// </summary>
    public string QueryStatus { get; set; }
    public DateTime? LastQueriedAt { get; set; }

    public SourceBindingVm()
    {
    }

    public SourceBindingVm(MetricSourceBinding binding, bool isCurrent)
    {
        Id = binding.Id;
        EnvId = binding.EnvId;
        MetricId = binding.MetricId;
        MetricVersionId = binding.MetricVersionId;
        MetricSourceId = binding.MetricSourceId;
        QueryConfiguration = binding.QueryConfiguration;
        CreatedAt = binding.CreatedAt;
        Revision = binding.Revision;
        IsCurrent = isCurrent;
        QueryStatus = binding.QueryStatus;
        LastQueriedAt = binding.LastQueriedAt;
    }
}
