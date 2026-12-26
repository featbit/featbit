using Application.Bases.Models;
using Application.Webhooks;
using Domain.Webhooks;

namespace Application.Services;

public interface IWebhookService : IService<Webhook>
{
    Task AddDeliveryAsync(WebhookDelivery delivery);

    /// <summary>
    /// Saves the last delivery only, so that it doesn't undo an edit made while the webhook was being sent.
    /// </summary>
    Task UpdateLastDeliveryAsync(Guid id, LastDelivery lastDelivery);

    Task<PagedResult<Webhook>> GetListAsync(Guid orgId, WebhookFilter filter);

    Task<List<Webhook>> GetByEventsAsync(Guid orgId, string[] events);

    Task<bool> IsNameUsedAsync(Guid orgId, string name);

    Task<PagedResult<WebhookDelivery>> GetDeliveriesAsync(Guid webhookId, WebhookDeliveryFilter filter);

    Task DeleteAsync(Guid id);
}