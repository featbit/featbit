using Domain.ReleaseHealth;

namespace Application.ReleaseHealth;

/// <summary>
/// The points one source binding collected. Points of different bindings come from different queries, so they are never
/// joined.
/// </summary>
public class BindingPointsVm
{
    public Guid BindingId { get; set; }

    /// <summary>
    /// The number of the metric version whose contract the points follow.
    /// </summary>
    public int MetricVersion { get; set; }

    public int Revision { get; set; }

    /// <summary>
    /// When the binding was saved. Its first query reads up to an hour back, so its points can overlap those of the
    /// binding it replaced.
    /// </summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>
    /// The points, oldest first. Never empty.
    /// </summary>
    public List<MetricPoint> Points { get; set; }
}
