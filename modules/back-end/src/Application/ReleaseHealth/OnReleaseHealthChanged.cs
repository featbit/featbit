#nullable enable

using Domain.AuditLogs;
using Domain.ReleaseHealth;

namespace Application.ReleaseHealth;

public record OnReleaseHealthChanged(
    Guid WorkspaceId,
    Guid OrganizationId,
    // For a release metric this is its project: a metric belongs to a project, and audit logs have no project column.
    Guid EnvId,
    string RefType,
    string Operation,
    AuditSnapshot Resource,
    DataChange Change,
    Guid OperatorId) : INotification
{
    /// <summary>
    /// Returns null if nothing changed.
    /// </summary>
    public AuditLog? GetAuditLog()
    {
        if (Change.Previous == Change.Current) return null;
        var keyword = Resource.GetKeyword();
        // An emoji takes two characters, and a database can reject a text that ends with only the first one.
        var maxLength = keyword.Length > 512 && char.IsHighSurrogate(keyword[511]) ? 511 : 512;

        return new AuditLog(
            WorkspaceId, OrganizationId, EnvId, Resource.Id.ToString(), RefType,
            keyword[..Math.Min(keyword.Length, maxLength)], Operation, Change, string.Empty, OperatorId);
    }
}

public class OnReleaseHealthChangedHandler(IAuditLogService logs) : INotificationHandler<OnReleaseHealthChanged>
{
    public async ValueTask Handle(OnReleaseHealthChanged notification, CancellationToken cancellationToken)
    {
        var log = notification.GetAuditLog();
        if (log != null)
        {
            await logs.AddOneAsync(log);
        }
    }
}
