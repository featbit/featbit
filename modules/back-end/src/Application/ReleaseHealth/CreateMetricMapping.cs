using Application.Bases;
using Application.Bases.Exceptions;
using Application.Services.ReleaseHealth;
using Domain.ReleaseHealth;

namespace Application.ReleaseHealth;

public class CreateMetricMappingPayload
{
    /// <summary>
    /// A metric of the environment's project.
    /// </summary>
    public Guid MetricId { get; set; }
}

public class CreateMetricMapping : CreateMetricMappingPayload, IRequest<MetricMappingVm>
{
    public Guid EnvId { get; set; }
    public string Key { get; set; }

    public CreateMetricMapping(Guid envId, string key, CreateMetricMappingPayload payload)
    {
        EnvId = envId;
        Key = key;
        MetricId = payload.MetricId;
    }
}

public class CreateMetricMappingValidator : AbstractValidator<CreateMetricMapping>
{
    public CreateMetricMappingValidator()
    {
        RuleFor(x => x.MetricId)
            .NotEmpty().WithErrorCode(ErrorCodes.Required("metricId"));
    }
}

public class CreateMetricMappingHandler(
    IFeatureFlagService flags,
    IEnvironmentService environments,
    IMetricService metrics,
    IFlagMetricMappingService mappings) : IRequestHandler<CreateMetricMapping, MetricMappingVm>
{
    public async ValueTask<MetricMappingVm> Handle(CreateMetricMapping request, CancellationToken cancellationToken)
    {
        var flag = await flags.GetAsync(request.EnvId, request.Key);
        var env = await environments.GetResourceDescriptorAsync(flag.EnvId);
        var metric = await metrics.GetAsync(request.MetricId);
        if (metric.ProjectId != env?.Project.Id)
        {
            throw new EntityNotFoundException(nameof(Metric), request.MetricId.ToString());
        }

        var mapped = await mappings.AnyAsync(x =>
            x.EnvId == flag.EnvId && x.FlagId == flag.Id && x.MetricId == metric.Id);
        if (mapped)
        {
            throw new BusinessException(ErrorCodes.MetricHasBeenMapped);
        }

        var mapping = new FlagMetricMapping(flag.EnvId, flag.Id, metric.Id);
        await mappings.AddOneAsync(mapping);

        return new MetricMappingVm(mapping);
    }
}
