using Application.AuditLogs;
using Application.Bases;
using Application.Users;
using Domain.AuditLogs;
using Domain.Policies;
using Domain.Targeting;

namespace Application.Segments;

public class UpdateTargetingPayload : ResourceChangeRequest
{
    /// <summary>
    /// The list of user keys explicitly included in the segment
    /// </summary>
    public string[] Included { get; set; } = [];

    /// <summary>
    /// The list of user keys explicitly excluded from the segment
    /// </summary>
    public string[] Excluded { get; set; } = [];

    /// <summary>
    /// The collection of match rules for targeting users in the segment
    /// </summary>
    public ICollection<MatchRule> Rules { get; set; } = [];
}

public class UpdateTargeting : UpdateTargetingPayload, IRequest<bool>
{
    public Guid WorkspaceId { get; set; }

    public Guid OrgId { get; set; }

    public Guid EnvId { get; set; }

    public Guid Id { get; set; }

    public PolicyStatement[] Permissions { get; set; }

    public UpdateTargeting(
        Guid workspaceId,
        Guid orgId,
        Guid envId,
        Guid segmentId,
        UpdateTargetingPayload payload,
        PolicyStatement[] permissions)
    {
        WorkspaceId = workspaceId;
        OrgId = orgId;
        EnvId = envId;
        Id = segmentId;
        Permissions = permissions;

        Included = payload.Included;
        Excluded = payload.Excluded;
        Rules = payload.Rules;
        Comment = payload.Comment;
    }
}

public class UpdateTargetingValidator : AbstractValidator<UpdateTargeting>
{
    public UpdateTargetingValidator()
    {
        RuleFor(x => x.Rules)
            .NotNull().WithErrorCode(ErrorCodes.Required("rules"))
            .Must(rules => rules != null && rules.All(rule => rule != null && rule.IsValid()))
            .WithErrorCode(ErrorCodes.Invalid("rules"));
        RuleFor(x => x.Rules).Custom((rules, context) =>
        {
            foreach (var failure in SemVerConditionValidator.Validate(rules?.Select(rule => rule?.Conditions)))
                context.AddFailure(failure);
        });
    }
}

public class UpdateTargetingHandler(
    ISegmentService service,
    SegmentPermissionGuard segmentGaurd,
    ICurrentUser currentUser,
    IPublisher publisher
) : IRequestHandler<UpdateTargeting, bool>
{
    public async ValueTask<bool> Handle(UpdateTargeting request, CancellationToken cancellationToken)
    {
        var segment = await service.GetAsync(request.Id);
        var dataChange = segment.UpdateTargeting(request.Included, request.Excluded, request.Rules);

        await segmentGaurd.EnsureChangeAllowedAsync(
            request.OrgId,
            request.EnvId,
            request.Id,
            dataChange,
            request.Permissions
        );

        await service.UpdateAsync(segment);

        // publish on segment change notification
        var notification = new OnSegmentChange(
            segment,
            request.WorkspaceId,
            request.OrgId,
            Operations.Update,
            dataChange,
            currentUser.Id,
            comment: request.Comment,
            isTargetingChange: true
        );
        await publisher.Publish(notification, cancellationToken);

        return true;
    }
}
