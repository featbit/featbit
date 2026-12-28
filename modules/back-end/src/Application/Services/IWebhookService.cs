using Application.Bases.Models;
using Application.Webhooks;
using Domain.Webhooks;

namespace Application.Services;

public interface IWebhookService : IService<Webhook>
{
    Task AddDeliveryAsync(WebhookDelivery delivery);

    /// <summary>
    /// Saves only the last delivery. Don't use UpdateAsync for this: it saves the whole webhook, so it can undo an edit
    /// made during the delivery, e.g. enable a webhook again that a user has just disabled.
    /// </summary>
    Task UpdateLastDeliveryAsync(Guid id, LastDelivery lastDelivery);

    Task<PagedResult<Webhook>> GetListAsync(Guid orgId, WebhookFilter filter);

    Task<List<Webhook>> GetByEventsAsync(Guid orgId, string[] events);

    Task<bool> IsNameUsedAsync(Guid orgId, string name);

    Task<PagedResult<WebhookDelivery>> GetDeliveriesAsync(Guid webhookId, WebhookDeliveryFilter filter);

    Task DeleteAsync(Guid id);
}