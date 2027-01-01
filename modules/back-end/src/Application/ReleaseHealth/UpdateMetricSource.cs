using Application.Bases.Exceptions;
using Application.Services.ReleaseHealth;
using Application.Users;
using Domain.AuditLogs;
using Domain.ReleaseHealth;

namespace Application.ReleaseHealth;

public class UpdateMetricSource : MetricSourcePayload, IRequest<MetricSourceVm>
{
    public Guid WorkspaceId { get; set; }
    public Guid OrgId { get; set; }
    public Guid EnvId { get; set; }
    public Guid Id { get; set; }

    public UpdateMetricSource(Guid workspaceId, Guid orgId, Guid envId, Guid id, MetricSourcePayload payload)
    {
        WorkspaceId = workspaceId;
        OrgId = orgId;
        EnvId = envId;
        Id = id;

        Name = payload.Name;
        ProviderType = payload.ProviderType;
        Settings = payload.Settings;
        Credential = payload.Credential;
    }
}

public class UpdateMetricSourceValidator : AbstractValidator<UpdateMetricSource>
{
    public UpdateMetricSourceValidator()
    {
        Include(new MetricSourcePayloadValidator());
    }
}

public class UpdateMetricSourceHandler(
    IMetricSourceService service, ICredentialProtector protector, ICurrentUser currentUser, IPublisher publisher)
    : IRequestHandler<UpdateMetricSource, MetricSourceVm>
{
    public async ValueTask<MetricSourceVm> Handle(
        UpdateMetricSource request,
        CancellationToken cancellationToken)
    {
        var metricSource = await service.GetAsync(request.EnvId, request.Id);
        var credential = request.Credential == null
            ? null
            : protector.Protect(metricSource.EnvId, request.Credential);

        var previousCredential = metricSource.Credential;
        var change = new DataChange(new SourceAuditSnapshot(metricSource));

        var credentialChanged = metricSource.Update(
            request.Name,
            request.ProviderType,
            request.Settings,
            credential
        );

        if (credentialChanged)
        {
            await service.UpdateAsync(metricSource);
        }
        else
        {
            // a concurrent update may have replaced the credential read above since, and the new one may belong to
            // another provider or endpoint than the settings saved here
            var saved = await service.UpdateKeepingCredentialAsync(metricSource);
            if (!saved)
            {
                throw new ConflictException(nameof(MetricSource), metricSource.Id);
            }
        }

        // A new endpoint or provider also counts as a credential change above, even without a credential to clear.
        DateTime? credentialChangedAt = metricSource.Credential == previousCredential ? null : metricSource.UpdatedAt;
        var current = new SourceAuditSnapshot(metricSource, credentialChangedAt);
        var notification = new OnReleaseHealthChanged(
            request.WorkspaceId, request.OrgId, request.EnvId, AuditLogRefTypes.ReleaseMetricSource, Operations.Update,
            current, change.To(current), currentUser.Id);
        await publisher.Publish(notification, cancellationToken);

        return new MetricSourceVm(metricSource);
    }
}
