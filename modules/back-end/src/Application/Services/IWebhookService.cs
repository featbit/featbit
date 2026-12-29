using Application.Bases.Models;
using Application.Webhooks;
using Domain.Webhooks;

namespace Application.Services;

public interface IWebhookService : IService<Webhook>
{
    Task<Webhook> GetAsync(Guid orgId, Guid id);

    Task AddDeliveryAsync(WebhookDelivery delivery);

    Task<PagedResult<Webhook>> GetListAsync(Guid orgId, WebhookFilter filter);

    Task<List<Webhook>> GetByEventsAsync(Guid orgId, string[] events);

    Task<bool> IsNameUsedAsync(Guid orgId, string name);

    /// <summary>
    /// Throws if the organization doesn't have every webhook. Doesn't check whether they are active or what they cover.
    /// </summary>
    Task EnsureExistAsync(Guid orgId, Guid[] ids);

    Task<PagedResult<WebhookDelivery>> GetDeliveriesAsync(Guid orgId, Guid webhookId, WebhookDeliveryFilter filter);

    Task DeleteAsync(Guid orgId, Guid id);
}