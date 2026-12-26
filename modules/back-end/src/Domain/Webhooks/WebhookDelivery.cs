using System.Net.Http.Headers;

namespace Domain.Webhooks;

public class WebhookDelivery : Entity
{
    private const string Hidden = "***";

    private static readonly string[] AlertVisibleHeaders =
        [WebhookHeaders.Delivery, WebhookHeaders.Event, WebhookHeaders.HookId];

    public Guid WebhookId { get; set; }

    public bool Success { get; set; }

    public string Events { get; set; }

    public object Request { get; set; }

    public object Response { get; set; }

    public object Error { get; set; }

    public DateTime StartedAt { get; set; }

    public DateTime EndedAt { get; set; }

    public WebhookDelivery(Guid webhookId, string events)
    {
        WebhookId = webhookId;
        Events = events;
    }

    public void Started() => StartedAt = DateTime.UtcNow;

    public void AddRequest(string url, HttpRequestHeaders headers, string payload)
    {
        Request = new
        {
            url = GetVisibleUrl(url, Events),
            headers = headers.ToDictionary(
                x => x.Key,
                x => IsAlert(Events) && !AlertVisibleHeaders.Contains(x.Key) ? Hidden : string.Join("; ", x.Value)
            ),
            payload
        };
    }

    /// <summary>
    /// The URL to show in delivery logs and test results. For an alert the path and query are hidden, because chat
    /// tools put a token in them.
    /// </summary>
    public static string GetVisibleUrl(string url, string events)
    {
        if (!IsAlert(events))
        {
            return url;
        }

        return Uri.TryCreate(url, UriKind.Absolute, out var uri) ? $"{uri.Scheme}://{uri.Authority}/{Hidden}" : Hidden;
    }

    private static bool IsAlert(string events) => WebhookEvents.AlertEvents.All.Contains(events);

    public async Task AddResponseAsync(HttpResponseMessage response)
    {
        var statusCode = (int)response.StatusCode;
        var reasonPhrase = response.ReasonPhrase;
        var headers = response.Headers.ToDictionary(x => x.Key, x => string.Join("; ", x.Value));

        string body;
        try
        {
            body = await response.Content.ReadAsStringAsync();
        }
        catch (Exception)
        {
            body = string.Empty;
        }

        Success = response.IsSuccessStatusCode;
        Response = new { statusCode, reasonPhrase, headers, body };
    }

    public void Ended() => EndedAt = DateTime.UtcNow;

    public void SetError(object error)
    {
        Error = error;
        Success = false;
    }

    public bool IsIgnored() => WebhookId == Guid.Empty;

    public static WebhookDelivery Ignored(string reason, string url, string payload) =>
        new(Guid.Empty, string.Empty)
        {
            Request = new
            {
                url,
                headers = new { },
                payload
            },
            Success = false,
            Error = new { message = reason }
        };
}