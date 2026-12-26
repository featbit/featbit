namespace Domain.Webhooks;

public static class WebhookHeaders
{
    /// <summary>
    /// A globally unique identifier (GUID) to identify the delivery
    /// </summary>
    public const string Delivery = "X-FeatBit-Delivery";

    /// <summary>
    /// The name of the event(s) that triggered the delivery. 
    /// </summary>
    public const string Event = "X-FeatBit-Event";

    /// <summary>
    /// The unique identifier of the webhook.
    /// </summary>
    public const string HookId = "X-FeatBit-Hook-ID";

    /// <summary>
    /// This header is sent if the webhook is configured with a secret. This is the HMAC hex digest of the request body, and is generated using the SHA-256 hash function and the secret as the HMAC key.
    /// </summary>
    public const string Signature = "X-FeatBit-Signature-256";

    /// <summary>
    /// Whether a custom header has the name of one of the headers above, in any case.
    /// </summary>
    public static bool HasReserved(KeyValuePair<string, string>[] headers)
    {
        string[] reserved = [Delivery, Event, HookId, Signature];

        return headers?.Any(x => reserved.Contains(x.Key, StringComparer.OrdinalIgnoreCase)) == true;
    }
}