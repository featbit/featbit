using Domain.ReleaseHealth;
using Domain.Webhooks;

namespace Application.Services;

public interface IWebhookSender
{
    Task<WebhookDelivery> SendAsync(Webhook webhook, Dictionary<string, object> dataObject);

    Task<WebhookDelivery> SendAsync(WebhookRequest request);

    /// <summary>
    /// Sends an alert event to a webhook of the alert's organization. The webhook is read again before every attempt,
    /// and sending stops when it can no longer receive the event or its URL has changed. Returns the last request, or an
    /// ignored delivery with the reason when sending was stopped.
    /// </summary>
    Task<WebhookDelivery> SendAsync(Guid webhookId, AlertEvent alert);
}