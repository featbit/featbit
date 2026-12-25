namespace Application.Policies;

public class GetPolicy : IRequest<PolicyVm>
{
    public Guid OrganizationId { get; set; }

    public Guid Id { get; set; }
}

public class GetPolicyHandler(IPolicyService service)
    : IRequestHandler<GetPolicy, PolicyVm>
{
    public async ValueTask<PolicyVm> Handle(GetPolicy request, CancellationToken cancellationToken)
    {
        var policy = await service.GetAsync(request.OrganizationId, request.Id);

        return new PolicyVm(policy);
    }
}
