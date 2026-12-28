using Application.Bases;
using Application.Bases.Exceptions;
using Application.ReleaseHealth;
using Application.Users;
using Domain.Webhooks;

namespace Application.Webhooks;

public class CreateWebhook : WebhookBase, IRequest<WebhookVm>
{
    public Guid OrgId { get; set; }

    public Webhook AsWebhook(Guid creatorId)
    {
        var webhook = new Webhook(OrgId, Name, Scopes, Url, Events, Headers, PayloadTemplateType, PayloadTemplate, Secret, IsActive, PreventEmptyPayloads, creatorId);
        return webhook;
    }
}

public class CreateWebhookValidator : AbstractValidator<CreateWebhook>
{
    public CreateWebhookValidator(IWebhookSender webhookSender)
    {
       Include(new WebhookBaseValidator());
       Include(new AlertWebhookValidator(webhookSender));
    }
}

public class CreateWebhookHandler : IRequestHandler<CreateWebhook, WebhookVm>
{
    private readonly IWebhookService _service;
    private readonly ICurrentUser _currentUser;

    public CreateWebhookHandler(IWebhookService service, ICurrentUser currentUser)
    {
        _service = service;
        _currentUser = currentUser;
    }

    public async ValueTask<WebhookVm> Handle(CreateWebhook request, CancellationToken cancellationToken)
    {
        if (await _service.IsNameUsedAsync(request.OrgId, request.Name))
        {
            throw new BusinessException(ErrorCodes.NameHasBeenUsed);
        }

        var webhook = request.AsWebhook(_currentUser.Id);
        await _service.AddOneAsync(webhook);

        var vm = new WebhookVm(webhook);
        return vm;
    }
}