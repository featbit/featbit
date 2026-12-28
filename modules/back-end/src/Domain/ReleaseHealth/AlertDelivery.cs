namespace Domain.ReleaseHealth;

/// <summary>
/// The final result of sending one alert event. <see cref="Webhooks.WebhookDelivery"/> is the log of one HTTP request:
/// it can't say why nothing was sent, and it is deleted with its webhook. This result is kept with the alert instead,
/// so it holds no address, credential or response.
/// </summary>
/// <param name="Status">One of <see cref="AlertDeliveryStatuses"/>.</param>
/// <param name="Reason">One of <see cref="AlertDeliveryReasons"/>, or null when it succeeded.</param>
/// <param name="DeliveryId">The X-FeatBit-Delivery header of every attempt, or null when no request was sent.</param>
/// <param name="AttemptedAt">When each request was sent.</param>
public record AlertDelivery(string Status, string Reason, Guid? DeliveryId, DateTime[] AttemptedAt);

public static class AlertDeliveryStatuses
{
    public const string Succeeded = "Succeeded";
    public const string Failed = "Failed";

    // not sent, because the webhook's own settings say so
    public const string Skipped = "Skipped";

    // the webhook can't be used for this alert, or no longer could before a retry
    public const string Unavailable = "Unavailable";
}

public static class AlertDeliveryReasons
{
    // deleted, or in another organization
    public const string WebhookNotFound = "WebhookNotFound";
    public const string WebhookDisabled = "WebhookDisabled";
    public const string OutOfScope = "OutOfScope";

    // subscribes to neither alert event, or only to the other one
    public const string NoAlertEvents = "NoAlertEvents";
    public const string NotSubscribed = "NotSubscribed";
    public const string EndpointChanged = "EndpointChanged";
    public const string EmptyPayload = "EmptyPayload";
    public const string InvalidTemplate = "InvalidTemplate";
    public const string RequestFailed = "RequestFailed";
}
