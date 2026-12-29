using System.Linq.Expressions;
using Application.AuditLogs;
using Application.Bases;
using Application.Bases.Exceptions;
using Application.Groups;
using Application.Identity;
using Application.Members;
using Application.Policies;
using Application.Services;
using Application.Users;
using Domain.AuditLogs;
using Domain.Groups;
using Domain.Organizations;
using Domain.Users;
using Domain.Policies;
using Mediator;

namespace Application.UnitTests.Handlers;

public class IamHandlerTests
{
    private readonly Guid _orgId = Guid.NewGuid();
    private readonly Guid _id = Guid.NewGuid();
    private readonly Mock<IPolicyService> _policies = new();
    private readonly Mock<IGroupService> _groups = new();
    private readonly Mock<IOrganizationService> _organizations = new();
    private readonly Mock<IMemberService> _members = new();
    private readonly IPublisher _publisher = Mock.Of<IPublisher>(MockBehavior.Strict);
    private readonly ICurrentUser _actor = Mock.Of<ICurrentUser>();
    private IamPermissionGuard Guard => new(_policies.Object, _groups.Object, _organizations.Object);
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task SystemPolicy_CannotBeDeleted()
    {
        var policy = new Policy(Guid.NewGuid(), "name", "key", "") { Id = _id, Type = PolicyTypes.SysManaged };
        _policies.Setup(x => x.GetAsync(_orgId, _id)).ReturnsAsync(policy);
        var delete = new DeletePolicyHandler(_policies.Object, Guard, _publisher, _actor);

        var error = await Assert.ThrowsAsync<BusinessException>(async () =>
            await delete.Handle(new DeletePolicy { OrganizationId = _orgId, PolicyId = _id }, Token));
        Assert.Equal(ErrorCodes.CannotModifySysManagedPolicy, error.Message);
        _policies.Verify(x => x.DeleteAsync(It.IsAny<Guid>()), Times.Never);
    }

    [Fact]
    public async Task DeletePolicy_RequiresRemovalFromDefaultPermissions()
    {
        var policy = new Policy(_orgId, "name", "key", "") { Id = _id };
        var defaults = new OrganizationPermissions { PolicyIds = [BuiltInPolicy.Developer, _id] };
        _organizations.Setup(x => x.GetAsync(_orgId)).ReturnsAsync(new Organization { DefaultPermissions = defaults });
        _policies.Setup(x => x.GetAsync(_orgId, _id)).ReturnsAsync(policy);
        var publisher = new Mock<IPublisher>();
        var handler = new DeletePolicyHandler(_policies.Object, Guard, publisher.Object, _actor);
        var request = new DeletePolicy { OrganizationId = _orgId, PolicyId = _id };

        var error = await Assert.ThrowsAsync<BusinessException>(async () => await handler.Handle(request, Token));
        Assert.Equal(ErrorCodes.PolicyIsDefault, error.Message);
        _policies.Verify(x => x.GetAuditSnapshotAsync(policy), Times.Never);
        _policies.Verify(x => x.DeleteAsync(It.IsAny<Guid>()), Times.Never);
        publisher.VerifyNoOtherCalls();

        defaults.PolicyIds.Remove(_id);
        await handler.Handle(request, Token);
        _policies.Verify(x => x.DeleteAsync(_id), Times.Once);
    }

    [Fact]
    public async Task DeleteGroup_RequiresRemovalFromDefaultPermissions()
    {
        var group = new Group(_orgId, "name", "") { Id = _id };
        var defaults = new OrganizationPermissions { GroupIds = [_id] };
        _organizations.Setup(x => x.GetAsync(_orgId)).ReturnsAsync(new Organization { DefaultPermissions = defaults });
        _groups.Setup(x => x.GetAsync(_orgId, _id)).ReturnsAsync(group);
        var publisher = new Mock<IPublisher>();
        var handler = new DeleteGroupHandler(_groups.Object, Guard, publisher.Object, _actor);
        var request = new DeleteGroup { OrganizationId = _orgId, Id = _id };

        var error = await Assert.ThrowsAsync<BusinessException>(async () => await handler.Handle(request, Token));
        Assert.Equal(ErrorCodes.GroupIsDefault, error.Message);
        _groups.Verify(x => x.GetAuditSnapshotAsync(group), Times.Never);
        _groups.Verify(x => x.DeleteAsync(It.IsAny<Guid>()), Times.Never);
        publisher.VerifyNoOtherCalls();

        defaults.GroupIds.Remove(_id);
        await handler.Handle(request, Token);
        _groups.Verify(x => x.DeleteAsync(_id), Times.Once);
    }

    [Fact]
    public async Task AddMember_RejectsMixedPolicyIdsBeforeCreatingUser()
    {
        var users = new Mock<IUserService>(MockBehavior.Strict);
        var policies = new[]
        {
            new Policy(_orgId, "local", "l", "") { Id = _id },
            new Policy(Guid.NewGuid(), "foreign", "f", "") { Id = Guid.NewGuid() }
        };
        _policies.Setup(x => x.CountAsync(It.IsAny<Expression<Func<Policy, bool>>>()))
            .ReturnsAsync((Expression<Func<Policy, bool>> predicate) => policies.LongCount(predicate.Compile()));
        var add = new AddMemberHandler(Mock.Of<IWorkspaceService>(), _organizations.Object, Guard,
            users.Object, Mock.Of<IIdentityService>(), _actor, _members.Object, _publisher);

        var payload = new AddMemberPayload { PolicyIds = [_id, policies[1].Id] };
        await Assert.ThrowsAsync<ForbiddenException>(async () =>
            await add.Handle(new AddMember(Guid.NewGuid(), _orgId, payload), Token));
        users.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task RemoveFromOrganization_RejectsNonMemberBeforeAuditOrRemoval()
    {
        var sender = new Mock<ISender>(MockBehavior.Strict);
        var remove = new RemoveFromOrganizationHandler(
            _organizations.Object, _members.Object, Guard, sender.Object, _publisher, _actor);

        await Assert.ThrowsAsync<ForbiddenException>(async () =>
            await remove.Handle(new RemoveFromOrganization { OrganizationId = _orgId, MemberId = _id }, Token));

        _organizations.Verify(x => x.ContainsUserAsync(_orgId, _id), Times.Once);
        _members.VerifyNoOtherCalls();
        sender.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task AddMember_NewAccount_ReturnsPasswordUsedForRegistration()
    {
        var user = new User(_id, "new@example.org", "hashed-password");
        var identity = new Mock<IIdentityService>();
        identity.Setup(x => x.RegisterByEmailAsync(user.Email, It.IsAny<string>(), UserOrigin.Local))
            .ReturnsAsync(RegisterResult.Ok(user));
        _policies.Setup(x => x.CountAsync(It.IsAny<Expression<Func<Policy, bool>>>())).ReturnsAsync(1L);
        _organizations.Setup(x => x.AddUserAsync(It.IsAny<OrganizationUser>(),
            It.IsAny<ICollection<Guid>>(), It.IsAny<ICollection<Guid>>())).ReturnsAsync(true);
        var handler = new AddMemberHandler(Mock.Of<IWorkspaceService>(), _organizations.Object, Guard,
            Mock.Of<IUserService>(), identity.Object, _actor, _members.Object, Mock.Of<IPublisher>());
        var payload = new AddMemberPayload { Email = user.Email, PolicyIds = [Guid.NewGuid()] };

        var result = await handler.Handle(new AddMember(Guid.NewGuid(), _orgId, payload), Token);

        Assert.False(string.IsNullOrWhiteSpace(result.InitialPassword));
        identity.Verify(x => x.RegisterByEmailAsync(user.Email, result.InitialPassword, UserOrigin.Local), Times.Once);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AddMember_RecordsCreationOnlyForNewMembership(bool added)
    {
        var user = new User(_id, "member@example.org", "password") { InitialPassword = "legacy-password" };
        var users = new Mock<IUserService>();
        users.Setup(x => x.FindOneAsync(It.IsAny<Expression<Func<User, bool>>>())).ReturnsAsync(user);
        _policies.Setup(x => x.CountAsync(It.IsAny<Expression<Func<Policy, bool>>>())).ReturnsAsync(1L);
        _organizations.Setup(x => x.AddUserAsync(
            It.Is<OrganizationUser>(u => u.OrganizationId == _orgId && u.UserId == _id),
            It.IsAny<ICollection<Guid>>(), It.IsAny<ICollection<Guid>>())).ReturnsAsync(added);
        var snapshot = new MemberAuditSnapshot(_id, "Member", $"member/{user.Email}", user.Email, [], []);
        _members.Setup(x => x.GetAuditSnapshotAsync(_id, _orgId)).ReturnsAsync(snapshot);
        var publisher = new Mock<IPublisher>();
        var handler = new AddMemberHandler(Mock.Of<IWorkspaceService>(), _organizations.Object, Guard,
            users.Object, Mock.Of<IIdentityService>(), _actor, _members.Object, publisher.Object);

        var payload = new AddMemberPayload { Email = user.Email, PolicyIds = [Guid.NewGuid()] };
        var result = await handler.Handle(new AddMember(Guid.NewGuid(), _orgId, payload), Token);

        Assert.Null(result.InitialPassword);
        publisher.Verify(x => x.Publish(It.Is<OnIamResourceChanged>(n =>
            n.Resource == snapshot && n.Change.IsCreation() == added && (n.GetAuditLog() != null) == added),
            It.IsAny<CancellationToken>()), Times.Once);
        _members.Verify(x => x.GetAuditSnapshotAsync(_id, _orgId), Times.Once);
        _organizations.Verify(x => x.ContainsUserAsync(_orgId, _id), Times.Never);
    }
}
