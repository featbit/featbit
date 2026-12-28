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
    /// Sends one alert event to one webhook. The methods above send to every webhook that subscribes to the event, but an
    /// alert rule selects its own webhook. Waits for the retries to finish and returns the result, because the caller has
    /// to record whether the alert was sent.
    /// </summary>
    Task<AlertDelivery> HandleAsync(Guid webhookId, AlertEvent alert);
}

public interface IGeneralWebhookHandler : IWebhookHandler;

public interface IScopedWebhookHandler : IWebhookHandler;