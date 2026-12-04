using Domain.Policies;

namespace Application.Policies;

public class PolicyVm
{
    public string Id { get; set; }

    public string Name { get; set; }

    public string Key { get; set; }

    public string Type { get; set; }

    public string Description { get; set; }

    public IEnumerable<PolicyStatement> Statements { get; set; }

    public DateTime? UpdatedAt { get; set; }

    public PolicyVm()
    {
    }

    public PolicyVm(Policy policy)
    {
        Id = policy.Id.ToString();
        Name = policy.Name;
        Key = policy.Key;
        Type = policy.Type;
        Description = policy.Description;
        Statements = policy.Statements ?? [];
        UpdatedAt = policy.UpdatedAt;
    }
}