using Application.Bases;
using Application.Bases.Exceptions;
using Application.Services.ReleaseHealth;
using Application.Users;
using Domain.AuditLogs;
using Domain.ReleaseHealth;

namespace Application.ReleaseHealth;

public class UpsertSourceBinding : SourceBindingPayload, IRequest<SourceBindingVm>
{
    public Guid WorkspaceId { get; set; }
    public Guid OrgId { get; set; }
    public Guid EnvId { get; set; }
    public Guid MetricId { get; set; }

    public UpsertSourceBinding(Guid workspaceId, Guid orgId, Guid envId, Guid metricId, SourceBindingPayload payload)
    {
        WorkspaceId = workspaceId;
        OrgId = orgId;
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
    IMetricService metrics,
    IMetricSourceService sources,
    IMetricSourceBindingService bindings,
    IMetricMonitorService monitors,
    ICurrentUser currentUser,
    IPublisher publisher) : IRequestHandler<UpsertSourceBinding, SourceBindingVm>
{
    public async ValueTask<SourceBindingVm> Handle(UpsertSourceBinding request, CancellationToken cancellationToken)
    {
        var metricVersionId = await bindings.GetCurrentMetricVersionIdAsync(request.EnvId, request.MetricId);
        var source = await sources.GetAsync(request.EnvId, request.MetricSourceId);

        var config = request.QueryConfiguration;
        if (!config.MatchesProvider(source.ProviderType))
        {
            throw new BusinessException(ErrorCodes.QueryProviderMismatch);
        }

        // a metric with a binding needs a monitor, so it can be resumed and paused
        var hasMonitor = await monitors.AnyAsync(x => x.EnvId == request.EnvId && x.MetricId == request.MetricId);
        if (!hasMonitor)
        {
            await monitors.AddOneAsync(new MetricMonitor(request.EnvId, request.MetricId));
        }

        var current = await bindings.GetCurrentAsync(request.EnvId, metricVersionId);
        if (current != null && current.HasSameConfiguration(source.Id, config))
        {
            return new SourceBindingVm(current, isCurrent: true);
        }

        var metric = await metrics.FindOneAsync(x => x.Id == request.MetricId);
        var currentSource = current == null ? null : await sources.FindOneAsync(x => x.Id == current.MetricSourceId);
        var change = new DataChange(current == null ? null : new BindingAuditSnapshot(current, metric, currentSource));

        var revision = checked((current?.Revision ?? 0) + 1);
        var binding = new MetricSourceBinding(request.EnvId, request.MetricId, metricVersionId, source.Id, config, revision);
        await bindings.AddOneAsync(binding);

        var saved = new BindingAuditSnapshot(binding, metric, source);
        var notification = new OnReleaseHealthChanged(
            request.WorkspaceId, request.OrgId, request.EnvId, AuditLogRefTypes.ReleaseMetricBinding,
            current == null ? Operations.Create : Operations.Update, saved, change.To(saved), currentUser.Id);
        await publisher.Publish(notification, cancellationToken);

        return new SourceBindingVm(binding, isCurrent: true);
    }
}
