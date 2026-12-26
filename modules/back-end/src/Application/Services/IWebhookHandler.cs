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
    /// Sends one alert event to the webhook its rule selects, and to no other. Waits for the retries to finish.
    /// </summary>
    Task<AlertDelivery> HandleAsync(Guid webhookId, AlertEvent alert);
}

public interface IGeneralWebhookHandler : IWebhookHandler;

public interface IScopedWebhookHandler : IWebhookHandler;