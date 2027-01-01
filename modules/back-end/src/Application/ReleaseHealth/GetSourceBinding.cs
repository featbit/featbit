using Application.Services.ReleaseHealth;

namespace Application.ReleaseHealth;

public class GetSourceBinding : IRequest<SourceBindingVm>
{
    public Guid EnvId { get; set; }
    public Guid MetricId { get; set; }
}

public class GetSourceBindingHandler(IMetricSourceBindingService bindings)
    : IRequestHandler<GetSourceBinding, SourceBindingVm>
{
    public async ValueTask<SourceBindingVm> Handle(GetSourceBinding request, CancellationToken cancellationToken)
    {
        var metricVersionId = await bindings.GetCurrentMetricVersionIdAsync(request.EnvId, request.MetricId);

        var binding = await bindings.GetCurrentAsync(request.EnvId, metricVersionId);
        return binding == null ? null : new SourceBindingVm(binding, isCurrent: true);
    }
}
