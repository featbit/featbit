using System.Text.RegularExpressions;
using Application.Bases;
using Application.Bases.Exceptions;
using Application.Services.ReleaseHealth;
using Application.Users;
using Domain.AuditLogs;
using Domain.ReleaseHealth;

namespace Application.ReleaseHealth;

public class CreateMetricPayload : MetricPayload
{
    /// <summary>
    /// Unique in the project and fixed after creation. Starts with a lowercase letter, followed by lowercase letters,
    /// digits or underscores, e.g. "checkout_error_rate".
    /// </summary>
    public string Key { get; set; }
}

public class CreateMetric : CreateMetricPayload, IRequest<MetricVm>
{
    public Guid WorkspaceId { get; set; }
    public Guid OrgId { get; set; }
    public Guid ProjectId { get; set; }

    public CreateMetric(Guid workspaceId, Guid orgId, Guid projectId, CreateMetricPayload payload)
    {
        WorkspaceId = workspaceId;
        OrgId = orgId;
        ProjectId = projectId;

        Key = payload.Key;
        Name = payload.Name;
        Description = payload.Description;
        Category = payload.Category;
        FractionDigits = payload.FractionDigits;
        ResultSemantics = payload.ResultSemantics;
        ResultContract = payload.ResultContract;
    }

    public Metric AsMetric(Guid creatorId)
    {
        return new Metric(
            ProjectId,
            Key,
            Name,
            Description,
            Category,
            FractionDigits,
            ResultSemantics,
            ResultContract,
            creatorId
        );
    }
}

public partial class CreateMetricValidator : AbstractValidator<CreateMetric>
{
    public CreateMetricValidator()
    {
        RuleFor(x => x.Key)
            .NotEmpty().WithErrorCode(ErrorCodes.Required("key"))
            .MaximumLength(128).WithErrorCode(ErrorCodes.Invalid("key"))
            .Matches(KeyRegex()).WithErrorCode(ErrorCodes.Invalid("key"));

        Include(new MetricPayloadValidator());
    }

    [GeneratedRegex(@"\A[a-z][a-z0-9_]*\z")]
    private static partial Regex KeyRegex();
}

public class CreateMetricHandler(IMetricService service, ICurrentUser currentUser, IPublisher publisher)
    : IRequestHandler<CreateMetric, MetricVm>
{
    public async ValueTask<MetricVm> Handle(CreateMetric request, CancellationToken cancellationToken)
    {
        var keyUsed = await service.AnyAsync(x => x.ProjectId == request.ProjectId && x.Key == request.Key);
        if (keyUsed)
        {
            throw new BusinessException(ErrorCodes.KeyHasBeenUsed);
        }

        var metric = request.AsMetric(currentUser.Id);
        await service.AddOneAsync(metric);

        var current = new MetricAuditSnapshot(metric);
        var notification = new OnReleaseHealthChanged(
            request.WorkspaceId, request.OrgId, request.ProjectId, AuditLogRefTypes.ReleaseMetric, Operations.Create,
            current, new DataChange(null).To(current), currentUser.Id);
        await publisher.Publish(notification, cancellationToken);

        return new MetricVm(metric, includeVersions: true);
    }
}
