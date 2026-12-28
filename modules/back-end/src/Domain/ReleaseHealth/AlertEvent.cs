using Domain.Environments;
using Domain.Webhooks;

namespace Domain.ReleaseHealth;

/// <summary>
/// The trigger or the recovery of an alert, sent to the webhook its rule selects.
/// </summary>
/// <param name="Id">The same each time this event is sent, so that a receiver can ignore duplicates.</param>
/// <param name="Resource">The environment the rule runs in, with its project and organization.</param>
/// <param name="Alert">The alert when the event happened.</param>
public record AlertEvent(Guid Id, ResourceDescriptor Resource, AlertSnapshot Alert)
{
    /// <summary>
    /// One of <see cref="WebhookEvents.AlertEvents"/>.
    /// </summary>
    public string Name => Alert.RecoveredAt == null
        ? WebhookEvents.AlertEvents.Triggered
        : WebhookEvents.AlertEvents.Recovered;

    public DateTime HappenedAt => Alert.RecoveredAt ?? Alert.TriggeredAt;
}
