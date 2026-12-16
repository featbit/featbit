using Domain.ReleaseHealth;

namespace Application.ReleaseHealth;

public class SourceBindingVm
{
    public Guid Id { get; set; }

    public Guid EnvId { get; set; }

    public Guid MetricId { get; set; }

    public Guid MetricVersionId { get; set; }

    public Guid MetricSourceId { get; set; }

    public int Revision { get; set; }

    public SourceQuery Query { get; set; }

    public string QueryStatus { get; set; }

    public DateTime? LastQueriedAt { get; set; }

    public DateTime CreatedAt { get; set; }

    public SourceBindingVm()
    {
    }

    public SourceBindingVm(SourceBinding binding)
    {
        Id = binding.Id;
        EnvId = binding.EnvId;
        MetricId = binding.MetricId;
        MetricVersionId = binding.MetricVersionId;
        MetricSourceId = binding.MetricSourceId;
        Revision = binding.Revision;
        Query = binding.Query;
        QueryStatus = binding.QueryStatus;
        LastQueriedAt = binding.LastQueriedAt;
        CreatedAt = binding.CreatedAt;
    }
}
