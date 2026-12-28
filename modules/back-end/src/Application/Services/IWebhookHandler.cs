using Domain.AuditLogs;
using Domain.FeatureFlags;
using Domain.ReleaseHealth;
using Domain.Segments;
using Domain.Webhooks;

namespace Application.Services;

public interface IWebhookHandler
{
    Task HandleAsync(FeatureFlag flag, DataChange dataChange, Guid operatorId);

    Task HandleAsync(Guid envId, Segment segment, DataChange dataChange, Guid operatorId);

    /// <summary>
    /// Sends one alert event to one webhook. The methods above send to every webhook that subscribes to the event, but an
    /// alert rule selects its own webhook. Waits for the retries to finish.
    /// </summary>
    Task<WebhookDelivery> HandleAsync(Guid webhookId, AlertEvent alert);
}

public interface IGeneralWebhookHandler : IWebhookHandler;

public interface IScopedWebhookHandler : IWebhookHandler;