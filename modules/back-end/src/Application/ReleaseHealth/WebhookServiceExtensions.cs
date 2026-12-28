using Application.Bases.Exceptions;
using Domain.ReleaseHealth;
using Domain.Webhooks;

namespace Application.ReleaseHealth;

public static class WebhookServiceExtensions
{
    /// <summary>
    /// Throws if the organization doesn't have the webhook of every rule. Whether a webhook is active, covers the
    /// environment and subscribes to alerts can change later, so that is only checked when an alert is sent.
    /// </summary>
    public static async Task EnsureExistAsync(this IWebhookService service, Guid orgId, List<GuardRule> rules)
    {
        var ids = rules.Select(x => x.WebhookId).Distinct().ToArray();
        var webhooks = await service.FindManyAsync(x => x.OrgId == orgId && ids.Contains(x.Id));

        var missing = ids.Except(webhooks.Select(x => x.Id)).ToArray();
        if (missing.Length > 0)
        {
            throw new EntityNotFoundException(nameof(Webhook), string.Join(", ", missing));
        }
    }
}
