using Domain.ReleaseHealth;

namespace Application.Services.ReleaseHealth;

public interface ISourceBindingService : IService<SourceBinding>
{
    /// <summary>
    /// Returns the current revision, the one with the highest number, of a metric version's binding in an
    /// environment, or null when there is none.
    /// </summary>
    Task<SourceBinding> GetCurrentAsync(Guid envId, Guid metricVersionId);

    /// <summary>
    /// Adds a revision. Adds nothing and returns false if the binding already has a revision with that number,
    /// which happens when another save added it first.
    /// </summary>
    Task<bool> TryAddAsync(SourceBinding binding);
}
