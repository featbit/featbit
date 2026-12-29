using Application.AuditLogs;
using Application.Bases;
using Application.Bases.Exceptions;
using Application.Members;
using Application.Services;
using Application.Users;
using Domain.AuditLogs;
using Domain.Organizations;
using Domain.Policies;
using Domain.Resources;
using Domain.Users;
using Domain.Workspaces;
using Mediator;
using Microsoft.Extensions.Configuration;

namespace Application.UnitTests.Handlers;

public class ResetMemberPasswordTests
{
    private readonly Guid _actor = Guid.NewGuid();
    private readonly User _target = new(Guid.NewGuid(), "member@example.org", "stored-hash");
    private readonly Organization _org = new() { Id = Guid.NewGuid(), WorkspaceId = Guid.NewGuid() };
    private readonly Mock<IMemberService> _members = new();
    private readonly Mock<IOrganizationService> _organizations = new();
    private readonly Mock<IUserService> _users = new();
    private readonly Mock<IIdentityService> _identity = new();
    private readonly Mock<IRefreshTokenService> _tokens = new();
    private readonly Mock<IPublisher> _publisher = new();
    private readonly IConfiguration _configuration = new ConfigurationBuilder().AddInMemoryCollection().Build();
    private readonly ResetMemberPassword _request;
    private readonly ResetMemberPasswordHandler _handler;
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public ResetMemberPasswordTests()
    {
        _request = new ResetMemberPassword
        {
            WorkspaceId = _org.WorkspaceId, OrganizationId = _org.Id, MemberId = _target.Id, IpAddress = "127.0.0.1"
        };
        _organizations.Setup(x => x.GetUserOrganizationsAsync(_org.WorkspaceId, _target.Id)).ReturnsAsync([_org]);
        _users.Setup(x => x.GetAsync(_target.Id)).ReturnsAsync(_target);
        _users.Setup(x => x.GetWorkspacesAsync(_target.Id)).ReturnsAsync([new Workspace { Id = _org.WorkspaceId }]);
        _handler = new ResetMemberPasswordHandler(_configuration, Mock.Of<ICurrentUser>(x => x.Id == _actor),
            _organizations.Object, _members.Object, _users.Object, _identity.Object, _tokens.Object, _publisher.Object);
    }

    [Fact]
    public async Task SaaS_ReportsFeatureNotImplementedBeforeLookingUpMemberships()
    {
        _configuration[HostingMode.SectionName] = HostingMode.SaaS;

        await Assert.ThrowsAsync<FeatureNotImplementedException>(async () => await _handler.Handle(_request, Token));
        _organizations.VerifyNoOtherCalls();
        _identity.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task RejectsSelfReset()
    {
        _request.MemberId = _actor;
        _organizations.Setup(x => x.GetUserOrganizationsAsync(_org.WorkspaceId, _actor)).ReturnsAsync([_org]);

        await AssertForbiddenAsync();
    }

    [Fact]
    public async Task RejectsNonMember()
    {
        _request.OrganizationId = Guid.NewGuid();

        await AssertForbiddenAsync();
    }

    [Theory]
    [InlineData(UserOrigin.Sso)]
    [InlineData(UserOrigin.OAuth)]
    public async Task RejectsExternalAccounts(string origin)
    {
        _target.Origin = origin;
        var error = await Assert.ThrowsAsync<BusinessException>(async () => await _handler.Handle(_request, Token));
        Assert.Equal(ErrorCodes.ExternalUserCannotChangePassword, error.Message);
        _identity.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task RejectsMemberSharedWithAnotherWorkspace()
    {
        _users.Setup(x => x.GetWorkspacesAsync(_target.Id)).ReturnsAsync([
            new Workspace { Id = _org.WorkspaceId },
            new Workspace { Id = Guid.NewGuid() }
        ]);

        await AssertForbiddenAsync();
    }

    [Fact]
    public async Task RejectsMemberWithoutWorkspaceMembership()
    {
        _users.Setup(x => x.GetWorkspacesAsync(_target.Id)).ReturnsAsync([]);

        await AssertForbiddenAsync();
    }

    [Fact]
    public async Task OwnerIsProtectedEvenWhenAlsoAdministrator()
    {
        _members.Setup(x => x.GetPoliciesAsync(_org.Id, _target.Id))
            .ReturnsAsync([PolicyWithId(BuiltInPolicy.Admin), PolicyWithId(BuiltInPolicy.Owner)]);
        _members.Setup(x => x.GetPoliciesAsync(_org.Id, _actor)).ReturnsAsync([PolicyWithId(BuiltInPolicy.Owner)]);

        await AssertForbiddenAsync();
    }

    [Fact]
    public async Task AdministratorCannotResetAnotherAdministrator()
    {
        _members.Setup(x => x.GetPoliciesAsync(_org.Id, _target.Id)).ReturnsAsync([PolicyWithId(BuiltInPolicy.Admin)]);
        _members.Setup(x => x.GetPoliciesAsync(_org.Id, _actor)).ReturnsAsync([PolicyWithId(BuiltInPolicy.Admin)]);

        await AssertForbiddenAsync();
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task RequiresMembershipAndEffectiveIamAccessInOtherOrganizations(bool member, bool deny)
    {
        var other = new Organization { Id = Guid.NewGuid(), WorkspaceId = _org.WorkspaceId };
        _organizations.Setup(x => x.GetUserOrganizationsAsync(_org.WorkspaceId, _target.Id)).ReturnsAsync([_org, other]);
        _organizations.Setup(x => x.ContainsUserAsync(other.Id, _actor)).ReturnsAsync(member);
        var policy = PolicyWithId(BuiltInPolicy.Developer);
        if (!member || deny)
        {
            policy.Statements = [new PolicyStatement { ResourceType = ResourceTypes.All, Effect = EffectType.Allow }];
            if (deny)
            {
                policy.Statements.Add(new PolicyStatement { ResourceType = ResourceTypes.All, Effect = EffectType.Deny });
            }
        }
        _members.Setup(x => x.GetPoliciesAsync(other.Id, _actor)).ReturnsAsync([policy]);

        await AssertForbiddenAsync();
    }

    [Fact]
    public async Task OwnerCanResetAdministratorAndRecordsSafeAuditInEachOrganization()
    {
        _target.Name = "Charlie Park";
        var other = new Organization { Id = Guid.NewGuid(), WorkspaceId = _org.WorkspaceId };
        _organizations.Setup(x => x.GetUserOrganizationsAsync(_org.WorkspaceId, _target.Id)).ReturnsAsync([_org, other]);
        _organizations.Setup(x => x.ContainsUserAsync(other.Id, _actor)).ReturnsAsync(true);
        _members.Setup(x => x.GetPoliciesAsync(other.Id, _target.Id)).ReturnsAsync([PolicyWithId(BuiltInPolicy.Admin)]);
        var owner = PolicyWithId(BuiltInPolicy.Owner);
        owner.Statements = [new PolicyStatement { ResourceType = ResourceTypes.All, Effect = EffectType.Allow }];
        _members.Setup(x => x.GetPoliciesAsync(other.Id, _actor)).ReturnsAsync([owner]);

        var result = await _handler.Handle(_request, Token);

        Assert.NotEmpty(result.Password);
        _identity.Verify(x => x.ResetPasswordAsync(_target, result.Password), Times.Once);
        _tokens.Verify(x => x.RevokeAllAsync(_target.Id, _request.IpAddress), Times.Once);
        foreach (var org in new[] { _org, other })
        {
            _publisher.Verify(x => x.Publish(It.Is<OnIamResourceChanged>(n =>
                n.OrganizationId == org.Id && n.OperatorId == _actor && n.Resource!.Id == _target.Id &&
                n.Operation == Operations.ResetMemberPassword && n.GetAuditLog() != null &&
                n.Comment == "Reset the password for Charlie Park (member@example.org)." &&
                !n.Change.Current.Contains(result.Password) && !n.Change.Previous.Contains(result.Password) &&
                !n.Change.Current.Contains(_target.Password) && !n.Change.Previous.Contains(_target.Password)),
                It.IsAny<CancellationToken>()), Times.Once);
        }
    }

    private async Task AssertForbiddenAsync()
    {
        await Assert.ThrowsAsync<ForbiddenException>(async () => await _handler.Handle(_request, Token));
        _identity.VerifyNoOtherCalls();
        _tokens.VerifyNoOtherCalls();
        _publisher.VerifyNoOtherCalls();
    }

    private static Policy PolicyWithId(Guid id) => new(Guid.Empty, "policy", "key", "") { Id = id };
}
