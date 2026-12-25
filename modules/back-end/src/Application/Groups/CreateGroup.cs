using Application.AuditLogs;
using Application.Users;
using Domain.AuditLogs;
using Application.Bases;
using Domain.Groups;

namespace Application.Groups;

public class CreateGroup : IRequest<GroupVm>
{
    public Guid WorkspaceId { get; set; }

    /// <summary>
    /// The ID of the organization the group belongs to. Retrieved from the request header.
    /// </summary>
    public Guid OrganizationId { get; set; }

    /// <summary>
    /// The name of the group.
    /// </summary>
    public string Name { get; set; }

    /// <summary>
    /// The description of the group.
    /// </summary>
    public string Description { get; set; }
}

public class CreateGroupValidator : AbstractValidator<CreateGroup>
{
    public CreateGroupValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithErrorCode(ErrorCodes.Required("name"));
    }
}

public class CreateGroupHandler(
    IGroupService service,
    IPublisher publisher,
    ICurrentUser currentUser)
    : IRequestHandler<CreateGroup, GroupVm>
{
    public async ValueTask<GroupVm> Handle(CreateGroup request, CancellationToken cancellationToken)
    {
        var group = new Group(request.OrganizationId, request.Name, request.Description);

        await service.AddOneAsync(group);

        var change = new DataChange(null);
        var current = await service.GetAuditSnapshotAsync(group);
        var notification = new OnIamResourceChanged(
            request.WorkspaceId,
            request.OrganizationId,
            AuditLogRefTypes.Group,
            Operations.CreateGroup,
            current,
            change.To(current),
            currentUser.Id
        );
        await publisher.Publish(notification, cancellationToken);

        return new GroupVm(group);
    }
}