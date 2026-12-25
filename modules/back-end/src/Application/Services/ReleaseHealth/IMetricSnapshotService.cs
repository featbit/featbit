using Domain.ReleaseHealth;

namespace Application.Services.ReleaseHealth;

public interface IMetricSnapshotService : IService<MetricSnapshot>
{
    /// <summary>
    /// Returns when the latest successful query of a binding started, or null if there is none since the given time.
    /// </summary>
    Task<DateTime?> GetLastSucceededAtAsync(Guid bindingId, DateTime since);

    /// <summary>
    /// Deletes the snapshots of every binding whose query started before the given time.
    /// </summary>
    Task DeleteBeforeAsync(DateTime queriedAt);
}
