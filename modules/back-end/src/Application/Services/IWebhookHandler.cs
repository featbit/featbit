using Domain.AuditLogs;
using Domain.FeatureFlags;
using Domain.ReleaseHealth;
using Domain.Segments;

namespace Application.Services;

public interface IWebhookHandler
{
    Task HandleAsync(FeatureFlag flag, DataChange dataChange, Guid operatorId);

    Task HandleAsync(Guid envId, Segment segment, DataChange dataChange, Guid operatorId);

    /// <summary>
    /// Sends the trigger or the recovery of an alert, only to the webhook its rule selects. The methods above send to every
    /// webhook that subscribes to the event.
    /// </summary>
    Task HandleAsync(Guid envId, WebhookAlert alert, Guid eventId, Guid webhookId);
}

public interface IGeneralWebhookHandler : IWebhookHandler;

public interface IScopedWebhookHandler : IWebhookHandler;