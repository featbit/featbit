using Application.Services.ReleaseHealth;
using Application.Users;
using Domain.AuditLogs;
using Domain.ReleaseHealth;

namespace Application.ReleaseHealth;

public class UpdateMetric : MetricPayload, IRequest<MetricVm>
{
    public Guid WorkspaceId { get; set; }
    public Guid OrgId { get; set; }
    public Guid ProjectId { get; set; }
    public Guid Id { get; set; }

    public UpdateMetric(Guid workspaceId, Guid orgId, Guid projectId, Guid id, MetricPayload payload)
    {
        WorkspaceId = workspaceId;
        OrgId = orgId;
        ProjectId = projectId;
        Id = id;

        Name = payload.Name;
        Description = payload.Description;
        Category = payload.Category;
        FractionDigits = payload.FractionDigits;
        ResultSemantics = payload.ResultSemantics;
        ResultContract = payload.ResultContract;
    }
}

public class UpdateMetricValidator : AbstractValidator<UpdateMetric>
{
    public UpdateMetricValidator()
    {
        Include(new MetricPayloadValidator());
    }
}

public class UpdateMetricHandler(IMetricService service, ICurrentUser currentUser, IPublisher publisher)
    : IRequestHandler<UpdateMetric, MetricVm>
{
    public async ValueTask<MetricVm> Handle(UpdateMetric request, CancellationToken cancellationToken)
    {
        var metric = await service.GetAsync(request.ProjectId, request.Id);
        var change = new DataChange(new MetricAuditSnapshot(metric));

        metric.Update(
            request.Name,
            request.Description,
            request.Category,
            request.FractionDigits,
            request.ResultSemantics,
            request.ResultContract,
            currentUser.Id
        );
        await service.UpdateAsync(metric);

        var current = new MetricAuditSnapshot(metric);
        var notification = new OnReleaseHealthChanged(
            request.WorkspaceId, request.OrgId, request.ProjectId, AuditLogRefTypes.ReleaseMetric, Operations.Update,
            current, change.To(current), currentUser.Id);
        await publisher.Publish(notification, cancellationToken);

        return new MetricVm(metric, includeVersions: true);
    }
}
