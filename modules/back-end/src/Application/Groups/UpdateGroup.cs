using Application.AuditLogs;
using Application.Users;
using Domain.AuditLogs;
using Application.Bases;

namespace Application.Groups;

public class UpdateGroup : IRequest<GroupVm>
{
    public Guid WorkspaceId { get; set; }

    public Guid OrganizationId { get; set; }

    /// <summary>
    /// The ID of the group to update. Retrieved from the URL path.
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// The new name for the group
    /// </summary>
    public string Name { get; set; }

    /// <summary>
    /// The new description for the group
    /// </summary>
    public string Description { get; set; }
}

public class UpdateGroupValidator : AbstractValidator<UpdateGroup>
{
    public UpdateGroupValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithErrorCode(ErrorCodes.Required("name"));
    }
}

public class UpdateGroupHandler(
    IGroupService service,
    IPublisher publisher,
    ICurrentUser currentUser)
    : IRequestHandler<UpdateGroup, GroupVm>
{
    public async ValueTask<GroupVm> Handle(UpdateGroup request, CancellationToken cancellationToken)
    {
        var group = await service.GetAsync(request.OrganizationId, request.Id);

        var previous = await service.GetAuditSnapshotAsync(group);
        var change = new DataChange(previous);

        group.Update(request.Name, request.Description);

        await service.UpdateAsync(group);

        var current = await service.GetAuditSnapshotAsync(group);
        var notification = new OnIamResourceChanged(
            request.WorkspaceId,
            request.OrganizationId,
            AuditLogRefTypes.Group,
            Operations.UpdateGroup,
            current,
            change.To(current),
            currentUser.Id
        );
        await publisher.Publish(notification, cancellationToken);

        return new GroupVm(group);
    }
}