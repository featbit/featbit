using Application.Bases.Models;
using Application.ReleaseHealth;
using Domain.ReleaseHealth;

namespace Application.Services.ReleaseHealth;

public interface IAlertService : IService<Alert>
{
    /// <summary>
    /// Returns a page of the alerts of a flag in its environment, newest first.
    /// </summary>
    Task<PagedResult<Alert>> GetListAsync(Guid envId, Guid flagId, AlertFilter filter);

    /// <summary>
    /// Saves the recovery of an alert. Returns false if the alert has already recovered.
    /// </summary>
    Task<bool> TryRecoverAsync(Alert alert);
}
