using System.Linq.Expressions;
using Application.AuditLogs;
using Application.Bases;
using Application.Bases.Exceptions;
using Application.Members;
using Application.Policies;
using Application.Services;
using Application.Users;
using Domain.AuditLogs;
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
    private readonly Mock<IOrganizationService> _organizations = new();
    private readonly Mock<IMemberService> _members = new();
    private readonly IPublisher _publisher = Mock.Of<IPublisher>(MockBehavior.Strict);
    private readonly ICurrentUser _actor = Mock.Of<ICurrentUser>();
    private IamPermissionGuard Guard => new(_policies.Object, Mock.Of<IGroupService>(), _organizations.Object);
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task SystemPolicy_CannotBeDeleted()
    {
        var policy = new Policy(Guid.NewGuid(), "name", "key", "") { Id = _id, Type = PolicyTypes.SysManaged };
        _policies.Setup(x => x.GetAsync(_orgId, _id)).ReturnsAsync(policy);
        var delete = new DeletePolicyHandler(_policies.Object, _publisher, _actor);

        var error = await Assert.ThrowsAsync<BusinessException>(async () =>
            await delete.Handle(new DeletePolicy { OrganizationId = _orgId, PolicyId = _id }, Token));
        Assert.Equal(ErrorCodes.CannotModifySysManagedPolicy, error.Message);
        _policies.Verify(x => x.DeleteAsync(It.IsAny<Guid>()), Times.Never);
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

        await Assert.ThrowsAsync<ForbiddenException>(async () =>
            await add.Handle(new AddMember { OrganizationId = _orgId, PolicyIds = [_id, policies[1].Id] }, Token));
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

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AddMember_RecordsCreationOnlyForNewMembership(bool added)
    {
        var user = new User(_id, "member@example.org", "password");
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

        await handler.Handle(new AddMember
        {
            OrganizationId = _orgId,
            Email = user.Email,
            PolicyIds = [Guid.NewGuid()]
        }, Token);

        publisher.Verify(x => x.Publish(It.Is<OnIamResourceChanged>(n =>
            n.Resource == snapshot && n.Change.IsCreation() == added && (n.GetAuditLog() != null) == added),
            It.IsAny<CancellationToken>()), Times.Once);
        _members.Verify(x => x.GetAuditSnapshotAsync(_id, _orgId), Times.Once);
        _organizations.Verify(x => x.ContainsUserAsync(_orgId, _id), Times.Never);
    }
}
