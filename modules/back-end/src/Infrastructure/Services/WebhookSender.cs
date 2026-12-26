using System.Net;
using System.Net.Mime;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Domain.ReleaseHealth;
using Domain.Utils;
using Domain.Webhooks;
using HandlebarsDotNet;
using Microsoft.Extensions.Logging;
using Microsoft.Security.AntiSSRF;

namespace Infrastructure.Services;

public class WebhookSender : IWebhookSender
{
    private readonly HttpClient _client;
    private readonly IWebhookService _webhookService;
    private readonly ILogger<WebhookSender> _logger;

    private readonly int _maxAttempts = 3;
    private readonly TimeSpan _timeout = TimeSpan.FromSeconds(10);
    private readonly TimeSpan _retryInterval = TimeSpan.FromSeconds(2);

    public WebhookSender(HttpClient client, IWebhookService webhookService, ILogger<WebhookSender> logger)
    {
        _client = client;
        _client.Timeout = _timeout;

        _webhookService = webhookService;
        _logger = logger;
    }

    public async Task<WebhookDelivery> SendAsync(Webhook webhook, Dictionary<string, object> dataObject)
    {
        var events = dataObject["events"].ToString()!;

        string payload;
        JsonDocument jsonDocument;
        try
        {
            var template = Handlebars.Compile(webhook.PayloadTemplate);
            payload = template(dataObject);
            jsonDocument = JsonDocument.Parse(payload);
        }
        catch (Exception ex)
        {
            var delivery = new WebhookDelivery(webhook.Id, events);
            var error = new
            {
                message = "Cannot construct a valid JSON payload by using the template and the data object",
                dataObject,
                payloadTemplate = webhook.PayloadTemplate,
                exceptionMessage = ex.Message
            };
            delivery.SetError(error);

            await AddDeliveryAsync(delivery);
            return delivery;
        }

        if (webhook.PreventEmptyPayloads && jsonDocument.RootElement.IsEmptyObject())
        {
            return WebhookDelivery.Ignored("Not allowed to send an empty JSON object", webhook.Url, payload);
        }

        var deliveryId = Guid.NewGuid().ToString("D");
        WebhookDelivery lastDelivery = null!;
        for (var attempt = 0; attempt < _maxAttempts; attempt++)
        {
            if (attempt > 0)
            {
                await Task.Delay(_retryInterval);
            }

            var request = new WebhookRequest(deliveryId, webhook, events, payload);
            lastDelivery = await SendAsync(request);

            // Add delivery log
            await AddDeliveryAsync(lastDelivery);

            if (lastDelivery.Success)
            {
                break;
            }
        }

        return lastDelivery;
    }

    public async Task<WebhookDelivery> SendAsync(WebhookRequest request)
    {
        var delivery = new WebhookDelivery(request.Id, request.Events);
        delivery.Started();

        try
        {
            var httpRequest = CreateWebhookHttpRequest();
            delivery.AddRequest(request.Url, httpRequest.Headers, request.Payload);

            var response = await _client.SendAsync(httpRequest);
            await delivery.AddResponseAsync(response);
        }
        catch (AntiSSRFException ex)
        {
            var url = WebhookDelivery.GetVisibleUrl(request.Url, request.Events);
            _logger.LogWarning("Blocked webhook request to '{Url}' due to AntiSSRF policy: {Message}", url, ex.Message);

            var error = new
            {
                message = "Webhook target is not allowed. The URL must be an absolute http/https URL that resolves to a public IP address."
            };
            delivery.SetError(error);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Exception occurred while sending webhook '{Name}'", request.Name);

            var error = new
            {
                message = ex.Message
            };
            delivery.SetError(error);
        }

        delivery.Ended();
        return delivery;

        HttpRequestMessage CreateWebhookHttpRequest()
        {
            var uri = string.IsNullOrEmpty(request.Url) ? null : new Uri(request.Url, UriKind.RelativeOrAbsolute);
            var message = new HttpRequestMessage(HttpMethod.Post, uri)
            {
                Version = HttpVersion.Version11,
                VersionPolicy = HttpVersionPolicy.RequestVersionOrLower
            };

            // add built-in headers
            message.Headers.Add(WebhookHeaders.Delivery, request.DeliveryId);
            message.Headers.Add(WebhookHeaders.Event, request.Events);
            message.Headers.Add(WebhookHeaders.HookId, request.Id.ToString("D"));
            if (!string.IsNullOrWhiteSpace(request.Secret))
            {
                var signature = ComputeSignature();
                message.Headers.Add(WebhookHeaders.Signature, $"sha256={signature}");
            }

            // add user specified headers
            foreach (var header in request.Headers)
            {
                if (message.Headers.Contains(header.Key))
                {
                    message.Headers.Remove(header.Key);
                }

                message.Headers.TryAddWithoutValidation(header.Key, header.Value);
            }

            // add content
            var content = new StringContent(request.Payload, Encoding.UTF8, MediaTypeNames.Application.Json);
            message.Content = content;

            return message;
        }

        string ComputeSignature()
        {
            var key = Encoding.UTF8.GetBytes(request.Secret);
            using var hmac = new HMACSHA256(key);
            var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(request.Payload));

            var signature = ToHexString(hash);
            return signature;

            string ToHexString(IReadOnlyCollection<byte> bytes)
            {
                var builder = new StringBuilder(bytes.Count * 2);
                foreach (var b in bytes)
                {
                    builder.Append($"{b:x2}");
                }

                return builder.ToString();
            }
        }
    }

    public async Task<AlertDelivery> SendAsync(Guid webhookId, AlertEvent alert)
    {
        var orgId = alert.Resource.Organization.Id;
        var deliveryId = Guid.NewGuid();
        var attemptedAt = new List<DateTime>();
        string? url = null;
        string? payload = null;

        for (var attempt = 0; attempt < _maxAttempts; attempt++)
        {
            if (attempt > 0)
            {
                await Task.Delay(_retryInterval);
            }

            var webhook = await _webhookService.FindOneAsync(x => x.OrgId == orgId && x.Id == webhookId);
            var blockReason = webhook == null
                ? AlertDeliveryReasons.WebhookNotFound
                : webhook.GetAlertBlockReason(alert);
            if (blockReason == null && attempt > 0 && webhook!.Url != url)
            {
                blockReason = AlertDeliveryReasons.EndpointChanged;
            }

            if (blockReason != null)
            {
                return attempt == 0 && blockReason == AlertDeliveryReasons.NotSubscribed
                    ? Outcome(AlertDeliveryStatuses.Skipped, blockReason)
                    : Outcome(AlertDeliveryStatuses.Unavailable, blockReason);
            }

            if (attempt == 0)
            {
                url = webhook!.Url;
                payload = Render(webhook.PayloadTemplate, alert);
                if (payload == null)
                {
                    var failure = new WebhookDelivery(webhookId, alert.Name);
                    failure.Started();
                    failure.SetError(new { message = "Cannot construct a valid JSON object by using the template" });
                    failure.Ended();

                    await SaveAlertDeliveryAsync(failure);
                    return Outcome(AlertDeliveryStatuses.Failed, AlertDeliveryReasons.InvalidTemplate);
                }

                if (webhook.PreventEmptyPayloads && JsonDocument.Parse(payload).RootElement.IsEmptyObject())
                {
                    return Outcome(AlertDeliveryStatuses.Skipped, AlertDeliveryReasons.EmptyPayload);
                }
            }

            var delivery = await SendAsync(new WebhookRequest(deliveryId.ToString("D"), webhook!, alert.Name, payload!));
            attemptedAt.Add(delivery.StartedAt);

            await SaveAlertDeliveryAsync(delivery);
            if (delivery.Success)
            {
                return Outcome(AlertDeliveryStatuses.Succeeded, null);
            }
        }

        return Outcome(AlertDeliveryStatuses.Failed, AlertDeliveryReasons.RequestFailed);

        AlertDelivery Outcome(string status, string? reason) =>
            new(status, reason, attemptedAt.Count > 0 ? deliveryId : null, attemptedAt.ToArray());
    }

    public bool CanRender(string payloadTemplate, AlertEvent alert) => Render(payloadTemplate, alert) != null;

    /// <summary>
    /// The request body for an alert event, or null when the template doesn't compile or doesn't give a JSON object. The
    /// error isn't returned, because it quotes the template.
    /// </summary>
    private static string? Render(string payloadTemplate, AlertEvent alert)
    {
        var dataObject = DataObjectBuilder
            .New([alert.Name], "System", alert.HappenedAt)
            .AddResourceDescriptor(alert.Resource)
            .AddAlert(alert)
            .AddChanges([]);

        try
        {
            var payload = Handlebars.Compile(payloadTemplate)(dataObject);
            using var document = JsonDocument.Parse(payload);
            return document.RootElement.ValueKind == JsonValueKind.Object ? payload : null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private async Task SaveAlertDeliveryAsync(WebhookDelivery delivery)
    {
        await AddDeliveryAsync(delivery);

        try
        {
            await _webhookService.UpdateLastDeliveryAsync(delivery.WebhookId, new LastDelivery(delivery));
        }
        catch (Exception ex)
        {
            // not thrown, because the caller would send the event again
            _logger.LogError(ex, "Failed to update the last delivery of the webhook");
        }
    }

    private async Task AddDeliveryAsync(WebhookDelivery theDelivery)
    {
        try
        {
            await _webhookService.AddDeliveryAsync(theDelivery);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to add webhook delivery log");
        }
    }
}