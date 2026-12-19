using Application.Bases;
using Application.Bases.Exceptions;
using Application.Services.ReleaseHealth;
using Domain.ReleaseHealth;

namespace Application.ReleaseHealth;

public class UpsertSourceBinding : SourceBindingPayload, IRequest<SourceBindingVm>
{
    public Guid EnvId { get; set; }
    public Guid MetricId { get; set; }

    public UpsertSourceBinding(Guid envId, Guid metricId, SourceBindingPayload payload)
    {
        EnvId = envId;
        MetricId = metricId;
        MetricSourceId = payload.MetricSourceId;
        QueryConfiguration = payload.QueryConfiguration;
    }
}

public class UpsertSourceBindingValidator : AbstractValidator<UpsertSourceBinding>
{
    public UpsertSourceBindingValidator()
    {
        Include(new SourceBindingPayloadValidator());
    }
}

public class UpsertSourceBindingHandler(
    IMetricSourceService sources,
    IMetricSourceBindingService bindings) : IRequestHandler<UpsertSourceBinding, SourceBindingVm>
{
    public async ValueTask<SourceBindingVm> Handle(UpsertSourceBinding request, CancellationToken cancellationToken)
    {
        var metricVersionId = await bindings.GetCurrentMetricVersionIdAsync(request.MetricId);
        var source = await sources.GetAsync(request.MetricSourceId);
        if (source.EnvId != request.EnvId)
        {
            throw new EntityNotFoundException(nameof(MetricSource), request.MetricSourceId.ToString());
        }

        var config = request.QueryConfiguration;
        if (!config.MatchesProvider(source.ProviderType))
        {
            throw new BusinessException(ErrorCodes.QueryProviderMismatch);
        }

        var current = await bindings.GetCurrentAsync(request.EnvId, metricVersionId);
        if (current != null && current.HasSameConfiguration(source.Id, config))
        {
            return new SourceBindingVm(current, isCurrent: true);
        }

        var revision = checked((current?.Revision ?? 0) + 1);
        var binding = new MetricSourceBinding(request.EnvId, request.MetricId, metricVersionId, source.Id, config, revision);
        await bindings.AddOneAsync(binding);

        return new SourceBindingVm(binding, isCurrent: true);
    }
}
