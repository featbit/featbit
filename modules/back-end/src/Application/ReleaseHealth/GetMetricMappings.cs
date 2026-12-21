using Application.Services.ReleaseHealth;

namespace Application.ReleaseHealth;

public class GetMetricMappings : IRequest<IEnumerable<MetricMappingVm>>
{
    public Guid EnvId { get; set; }
    public string Key { get; set; }
}

public class GetMetricMappingsHandler(IFeatureFlagService flags, IFlagMetricMappingService mappings)
    : IRequestHandler<GetMetricMappings, IEnumerable<MetricMappingVm>>
{
    public async ValueTask<IEnumerable<MetricMappingVm>> Handle(
        GetMetricMappings request, CancellationToken cancellationToken)
    {
        var flag = await flags.GetAsync(request.EnvId, request.Key);

        var list = await mappings.GetListAsync(flag.EnvId, flag.Id);
        return list.Select(x => new MetricMappingVm(x));
    }
}
