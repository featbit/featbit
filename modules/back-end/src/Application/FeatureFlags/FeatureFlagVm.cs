using Application.AuditLogs;
using Application.Users;
using Domain.FeatureFlags;

namespace Application.FeatureFlags;

public class FeatureFlagVm
{
    public Guid Id { get; set; }

    public string Name { get; set; }

    public string Description { get; set; }

    public string Key { get; set; }

    public bool IsEnabled { get; set; }

    public string VariationType { get; set; }

    public ICollection<Variation> Variations { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    public UserVm Creator { get; set; }

    /// <summary>
    /// The possible variation value(s) that would be returned. 
    /// </summary>
    public Serves Serves { get; set; }

    public ICollection<string> Tags { get; set; }

    public LastChangeVm LastChange { get; set; }

    public FeatureFlagVm()
    {
    }

    public FeatureFlagVm(FeatureFlag flag)
    {
        Id = flag.Id;
        Name = flag.Name;
        Description = flag.Description;
        Key = flag.Key;
        IsEnabled = flag.IsEnabled;
        VariationType = flag.VariationType;
        Variations = flag.Variations ?? [];
        CreatedAt = flag.CreatedAt;
        UpdatedAt = flag.UpdatedAt;
        Serves = flag.Serves();
        Tags = flag.Tags ?? [];
    }
}