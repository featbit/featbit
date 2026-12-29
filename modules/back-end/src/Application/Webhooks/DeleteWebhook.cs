namespace Application.Webhooks;

public class DeleteWebhook : IRequest<bool>
{
    public Guid OrgId { get; set; }

    public Guid Id { get; set; }
}

public class DeleteWebhookHandler : IRequestHandler<DeleteWebhook, bool>
{
    private readonly IWebhookService _service;

    public DeleteWebhookHandler(IWebhookService service)
    {
        _service = service;
    }

    public async ValueTask<bool> Handle(DeleteWebhook request, CancellationToken cancellationToken)
    {
        await _service.DeleteAsync(request.OrgId, request.Id);
        return true;
    }
}