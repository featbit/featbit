using System.Text.Json;
using Application.Bases;
using Domain.Utils;
using Domain.Webhooks;

namespace Application.Webhooks;

public class SendWebhook : WebhookRequest, IRequest<WebhookDelivery>
{
}

public class SendWebhookValidator : AbstractValidator<SendWebhook>
{
    public SendWebhookValidator()
    {
        RuleFor(x => x.DeliveryId)
            .NotEmpty().WithErrorCode(ErrorCodes.Required("deliveryId"));

        RuleFor(x => x.Url)
            .NotEmpty().WithErrorCode(ErrorCodes.Required("url"));

        RuleFor(x => x.Events)
            .NotEmpty().WithErrorCode(ErrorCodes.Required("events"));

        RuleFor(x => x.Payload)
            .NotEmpty().WithErrorCode(ErrorCodes.Required("payload"))
            .Must(x =>
            {
                try
                {
                    using var _ = JsonDocument.Parse(x);
                    return true;
                }
                catch (JsonException)
                {
                    return false;
                }
            }).WithErrorCode(ErrorCodes.Invalid("payload"));

        // A custom header can replace ours. Existing flag and segment webhooks may use that, so only alerts forbid it.
        RuleFor(x => x.Headers)
            .Must(x => !WebhookHeaders.HasReserved(x))
            .When(x => WebhookEvents.AlertEvents.All.Contains(x.Events))
            .WithErrorCode(ErrorCodes.Invalid("headers"));
    }
}

public class SendWebhookHandler : IRequestHandler<SendWebhook, WebhookDelivery>
{
    private readonly IWebhookSender _webhookSender;

    public SendWebhookHandler(IWebhookSender webhookSender)
    {
        _webhookSender = webhookSender;
    }

    public async ValueTask<WebhookDelivery> Handle(SendWebhook request, CancellationToken cancellationToken)
    {
        using var json = JsonDocument.Parse(request.Payload);
        if (request.PreventEmptyPayloads && json.RootElement.IsEmptyObject())
        {
            // An alert URL can hold a chat tool's token. Sending hides it, but nothing is sent here, so hide it now.
            var url = WebhookDelivery.GetVisibleUrl(request.Url, request.Events);
            return WebhookDelivery.Ignored("Not allowed to send an empty JSON object", url, request.Payload);
        }

        var delivery = await _webhookSender.SendAsync(request);
        return delivery;
    }
}