using Application.Bases.Models;
using Application.ReleaseHealth;
using Domain.ReleaseHealth;

namespace Application.Services.ReleaseHealth;

public interface IAlertService : IService<Alert>
{
    /// <summary>
    /// Returns one page of a flag's alerts, newest first.
    /// </summary>
    Task<PagedResult<Alert>> GetListAsync(Guid envId, Guid flagId, AlertFilter filter);

    /// <summary>
    /// Closes an alert and saves its recovery. Returns false if the alert was already closed.
    /// </summary>
    Task<bool> TryRecoverAsync(Alert alert);
}
