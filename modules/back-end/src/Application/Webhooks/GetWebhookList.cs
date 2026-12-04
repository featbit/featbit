using Application.Bases.Models;
using Application.Users;
using Domain.Organizations;

namespace Application.Webhooks;

public class GetWebhookList : IRequest<PagedResult<WebhookVm>>
{
    public Guid OrgId { get; set; }

    public WebhookFilter Filter { get; set; }
}

public class GetWebhookListHandler(
    IWebhookService webhookService,
    IUserService userService,
    IOrganizationService organizationService)
    : IRequestHandler<GetWebhookList, PagedResult<WebhookVm>>
{
    public async ValueTask<PagedResult<WebhookVm>> Handle(GetWebhookList request, CancellationToken cancellationToken)
    {
        var webhooks =
            await webhookService.GetListAsync(request.OrgId, request.Filter);

        var creatorIds = webhooks.Items.Select(x => x.CreatorId);
        var creators = await userService.GetListAsync(creatorIds);

        var webhookVms = webhooks.Select(webhook => new WebhookVm(webhook));
        foreach (var webhook in webhooks.Items)
        {
            var vm = webhookVms.Items.First(x => x.Id == webhook.Id);
            var creator = creators.FirstOrDefault(x => x.Id == webhook.CreatorId);
            vm.Creator = creator == null ? null : new UserVm(creator);

            var scopeStrings = vm.Scopes.Select(scope => new ScopeString(scope)).ToArray();
            vm.ScopeNames = await organizationService.GetScopesAsync(scopeStrings);
        }

        return webhookVms;
    }
}