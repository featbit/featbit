using Application.Bases.Exceptions;
using Domain.Organizations;

namespace Application.Organizations;

public class GetOrganization : IRequest<OrganizationVm>
{
    public Guid OrganizationId { get; set; }

    public Guid Id { get; set; }
}

public class GetOrganizationHandler : IRequestHandler<GetOrganization, OrganizationVm>
{
    private readonly IOrganizationService _organizationService;

    public GetOrganizationHandler(IOrganizationService organizationService)
    {
        _organizationService = organizationService;
    }

    public async ValueTask<OrganizationVm> Handle(GetOrganization request, CancellationToken cancellationToken)
    {
        if (request.Id != request.OrganizationId)
        {
            throw new EntityNotFoundException(nameof(Organization), request.Id.ToString());
        }

        var organization = await _organizationService.GetAsync(request.Id);
        return new OrganizationVm(organization);
    }
}