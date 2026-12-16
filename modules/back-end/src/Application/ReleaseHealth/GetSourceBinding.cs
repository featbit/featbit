using Application.Services.ReleaseHealth;

namespace Application.ReleaseHealth;

public class GetSourceBinding : IRequest<SourceBindingVm>
{
    public Guid EnvId { get; set; }

    public Guid MetricId { get; set; }
}

public class GetSourceBindingHandler(SourceBindingChecks checks, ISourceBindingService service)
    : IRequestHandler<GetSourceBinding, SourceBindingVm>
{
    /// <returns>The current revision for the metric's current version, or null when it has none.</returns>
    public async ValueTask<SourceBindingVm> Handle(GetSourceBinding request, CancellationToken cancellationToken)
    {
        var version = await checks.GetCurrentVersionAsync(request.EnvId, request.MetricId);
        var binding = await service.GetCurrentAsync(request.EnvId, version.Id);

        return binding == null ? null : new SourceBindingVm(binding);
    }
}
