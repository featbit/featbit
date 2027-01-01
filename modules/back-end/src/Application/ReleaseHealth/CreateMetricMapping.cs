using Application.Bases;
using Application.Bases.Exceptions;
using Application.Services.ReleaseHealth;
using Application.Users;
using Domain.AuditLogs;
using Domain.ReleaseHealth;

namespace Application.ReleaseHealth;

public class CreateMetricMappingPayload
{
    /// <summary>
    /// A metric of the environment's project.
    /// </summary>
    public Guid MetricId { get; set; }

    /// <summary>
    /// The alert rules. Leave them out to only show the metric.
    /// </summary>
    public List<GuardRule> Rules { get; set; }
}

public class CreateMetricMapping : CreateMetricMappingPayload, IRequest<MetricMappingVm>
{
    public Guid WorkspaceId { get; set; }
    public Guid OrgId { get; set; }
    public Guid EnvId { get; set; }
    public string Key { get; set; }

    public CreateMetricMapping(Guid workspaceId, Guid orgId, Guid envId, string key, CreateMetricMappingPayload payload)
    {
        WorkspaceId = workspaceId;
        OrgId = orgId;
        EnvId = envId;
        Key = key;
        MetricId = payload.MetricId;
        Rules = payload.Rules ?? [];
    }
}

public class CreateMetricMappingValidator : AbstractValidator<CreateMetricMapping>
{
    public CreateMetricMappingValidator()
    {
        RuleFor(x => x.MetricId)
            .NotEmpty().WithErrorCode(ErrorCodes.Required("metricId"));

        RuleFor(x => x.Rules)
            .Must(rules => rules.All(rule => rule?.IsValid() == true))
            .WithErrorCode(ErrorCodes.Invalid("rules"));
    }
}

public class CreateMetricMappingHandler(
    IFeatureFlagService flags,
    IEnvironmentService environments,
    IMetricService metrics,
    IWebhookService webhooks,
    IFlagMetricMappingService mappings,
    ICurrentUser currentUser,
    IPublisher publisher) : IRequestHandler<CreateMetricMapping, MetricMappingVm>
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

        await webhooks.EnsureExistAsync(env.Organization.Id, request.Rules.Select(x => x.WebhookId).ToArray());

        var mapping = new FlagMetricMapping(flag.EnvId, flag.Id, metric.Id, request.Rules);
        await mappings.AddOneAsync(mapping);

        var current = await mappings.GetAuditSnapshotAsync(mapping, flag);
        var notification = new OnReleaseHealthChanged(
            request.WorkspaceId, request.OrgId, request.EnvId, AuditLogRefTypes.FlagReleaseMetric, Operations.Create,
            current, new DataChange(null).To(current), currentUser.Id);
        await publisher.Publish(notification, cancellationToken);

        return new MetricMappingVm(mapping);
    }
}
