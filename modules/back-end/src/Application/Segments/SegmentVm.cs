using Domain.Segments;

namespace Application.Segments;

public class SegmentVm
{
    public string Id { get; set; }

    public string Name { get; set; }

    public string Key { get; set; }

    public string Type { get; set; }

    public ICollection<string> Scopes { get; set; }

    public string[] Tags { get; set; }

    public string Description { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    public SegmentVm()
    {
    }

    public SegmentVm(Segment segment)
    {
        Id = segment.Id.ToString();
        Name = segment.Name;
        Key = segment.Key;
        Type = segment.Type;
        Scopes = segment.Scopes ?? [];
        Tags = segment.Tags ?? [];
        Description = segment.Description;
        CreatedAt = segment.CreatedAt;
        UpdatedAt = segment.UpdatedAt;
    }
}