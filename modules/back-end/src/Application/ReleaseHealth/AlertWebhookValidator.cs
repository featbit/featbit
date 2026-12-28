using Application.Bases;
using Application.Webhooks;
using Domain.ReleaseHealth;
using Domain.Webhooks;

namespace Application.ReleaseHealth;

/// <summary>
/// The extra checks for a webhook that subscribes to alert events.
/// </summary>
public class AlertWebhookValidator : AbstractValidator<WebhookBase>
{
    public AlertWebhookValidator(IWebhookSender webhookSender)
    {
        RuleFor(x => x.Headers)
            .Must(x => !WebhookHeaders.HasReserved(x))
            .When(x => x.Events?.Any(WebhookEvents.AlertEvents.All.Contains) == true)
            .WithErrorCode(ErrorCodes.Invalid("headers"));

        foreach (var name in WebhookEvents.AlertEvents.All)
        {
            RuleFor(x => x.PayloadTemplate)
                .Must(x => webhookSender.CanRender(x, AlertEvent.Sample(name)))
                .When(x => x.Events?.Contains(name) == true && !string.IsNullOrEmpty(x.PayloadTemplate))
                .WithErrorCode(ErrorCodes.Invalid($"payloadTemplate.{name}"));
        }
    }
}
