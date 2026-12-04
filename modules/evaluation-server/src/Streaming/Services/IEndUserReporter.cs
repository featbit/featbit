using Domain.EndUsers;

namespace Streaming.Services;

public interface IEndUserReporter
{
    /// <summary>
    /// Publishes the end user's profile subject to short-term deduplication, and publishes
    /// usage for MAU tracking on every call. Monthly user deduplication is handled downstream.
    /// </summary>
    Task ReportAsync(Guid envId, EndUser user);
}
