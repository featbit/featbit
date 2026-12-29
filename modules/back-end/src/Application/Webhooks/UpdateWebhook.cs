using Application.Users;

namespace Application.Webhooks;

public class UpdateWebhookPayload : WebhookBase
{
}

public class UpdateWebhook : UpdateWebhookPayload, IRequest<WebhookVm>
{
    public Guid OrgId { get; }

    public Guid Id { get; }

    public UpdateWebhook(Guid orgId, Guid id, UpdateWebhookPayload payload)
    {
        OrgId = orgId;
        Id = id;

        Name = payload.Name;
        Scopes = payload.Scopes;
        Url = payload.Url;
        Events = payload.Events;
        Headers = payload.Headers;
        PayloadTemplateType = payload.PayloadTemplateType;
        PayloadTemplate = payload.PayloadTemplate;
        Secret = payload.Secret;
        IsActive = payload.IsActive;
        PreventEmptyPayloads = payload.PreventEmptyPayloads;
    }
}

public class UpdateWebhookValidator : AbstractValidator<UpdateWebhook>
{
    public UpdateWebhookValidator()
    {
        Include(new WebhookBaseValidator());
    }
}

public class UpdateWebhookHandler : IRequestHandler<UpdateWebhook, WebhookVm>
{
    private readonly IWebhookService _service;
    private readonly ICurrentUser _currentUser;

    public UpdateWebhookHandler(IWebhookService service, ICurrentUser currentUser)
    {
        _service = service;
        _currentUser = currentUser;
    }

    public async ValueTask<WebhookVm> Handle(UpdateWebhook request, CancellationToken cancellationToken)
    {
        var webhook = await _service.GetAsync(request.OrgId, request.Id);
        webhook.Update(
            request.Name,
            request.Scopes,
            request.Url,
            request.Events,
            request.Headers,
            request.PayloadTemplateType,
            request.PayloadTemplate,
            request.Secret,
            request.IsActive,
            request.PreventEmptyPayloads,
            _currentUser.Id
        );

        await _service.UpdateAsync(webhook);

        var vm = new WebhookVm(webhook);
        return vm;
    }
}