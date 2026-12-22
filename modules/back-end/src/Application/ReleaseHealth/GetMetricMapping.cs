using Application.Bases.Exceptions;
using Application.Services.ReleaseHealth;
using Domain.ReleaseHealth;

namespace Application.ReleaseHealth;

public class GetMetricMapping : IRequest<MetricMappingVm>
{
    public Guid EnvId { get; set; }
    public string Key { get; set; }
    public Guid Id { get; set; }
}

public class GetMetricMappingHandler(IFeatureFlagService flags, IFlagMetricMappingService mappings)
    : IRequestHandler<GetMetricMapping, MetricMappingVm>
{
    public async ValueTask<MetricMappingVm> Handle(GetMetricMapping request, CancellationToken cancellationToken)
    {
        var flag = await flags.GetAsync(request.EnvId, request.Key);
        var mapping = await mappings.GetAsync(request.Id);
        if (mapping.FlagId != flag.Id)
        {
            throw new EntityNotFoundException(nameof(FlagMetricMapping), request.Id.ToString());
        }

        return new MetricMappingVm(mapping);
    }
}
