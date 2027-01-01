using Application.Services.ReleaseHealth;
using Application.Users;
using Domain.AuditLogs;
using Domain.ReleaseHealth;

namespace Application.ReleaseHealth;

public class CreateMetricSource : MetricSourcePayload, IRequest<MetricSourceVm>
{
    public Guid WorkspaceId { get; set; }
    public Guid OrgId { get; set; }
    public Guid EnvId { get; set; }

    public CreateMetricSource(Guid workspaceId, Guid orgId, Guid envId, MetricSourcePayload payload)
    {
        WorkspaceId = workspaceId;
        OrgId = orgId;
        EnvId = envId;

        Name = payload.Name;
        ProviderType = payload.ProviderType;
        Settings = payload.Settings;
        Credential = payload.Credential;
    }

    public MetricSource AsMetricSource(string protectedCredential)
    {
        return new MetricSource(EnvId, Name, ProviderType, Settings, protectedCredential);
    }
}

public class CreateMetricSourceValidator : AbstractValidator<CreateMetricSource>
{
    public CreateMetricSourceValidator()
    {
        Include(new MetricSourcePayloadValidator());
    }
}

public class CreateMetricSourceHandler(
    IMetricSourceService service, ICredentialProtector protector, ICurrentUser currentUser, IPublisher publisher)
    : IRequestHandler<CreateMetricSource, MetricSourceVm>
{
    public async ValueTask<MetricSourceVm> Handle(
        CreateMetricSource request,
        CancellationToken cancellationToken)
    {
        var credential = request.Credential == null
            ? null
            : protector.Protect(request.EnvId, request.Credential);

        var metricSource = request.AsMetricSource(credential);
        await service.AddOneAsync(metricSource);

        var current = new SourceAuditSnapshot(metricSource);
        var notification = new OnReleaseHealthChanged(
            request.WorkspaceId, request.OrgId, request.EnvId, AuditLogRefTypes.ReleaseMetricSource, Operations.Create,
            current, new DataChange(null).To(current), currentUser.Id);
        await publisher.Publish(notification, cancellationToken);

        return new MetricSourceVm(metricSource);
    }
}