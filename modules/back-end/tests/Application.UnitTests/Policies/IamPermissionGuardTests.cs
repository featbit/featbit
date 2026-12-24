using System.Linq.Expressions;
using Application.Bases;
using Application.Bases.Exceptions;
using Application.Policies;
using Application.Services;
using Domain.Groups;
using Domain.Policies;

namespace Application.UnitTests.Policies;

public class IamPermissionGuardTests
{
    private readonly Guid _orgId = Guid.NewGuid();
    private readonly Guid _memberId = Guid.NewGuid();
    private readonly Policy _local;
    private readonly Policy _foreign;
    private readonly Policy _shared;
    private readonly Group _localGroup;
    private readonly Group _foreignGroup;
    private readonly IamPermissionGuard _guard;

    public IamPermissionGuardTests()
    {
        var otherOrgId = Guid.NewGuid();
        _local = new Policy(_orgId, "local", "local", "") { Id = Guid.NewGuid() };
        _foreign = new Policy(otherOrgId, "foreign", "foreign", "") { Id = Guid.NewGuid() };
        _shared = new Policy(_orgId, "shared", "shared", "")
        {
            Id = Guid.NewGuid(),
            OrganizationId = null,
            Type = PolicyTypes.SysManaged
        };
        _localGroup = new Group(_orgId, "local", "") { Id = Guid.NewGuid() };
        _foreignGroup = new Group(otherOrgId, "foreign", "") { Id = Guid.NewGuid() };

        var policies = new Mock<IPolicyService>();
        var groups = new Mock<IGroupService>();
        var organizations = new Mock<IOrganizationService>();
        SetupQueries(policies.As<IService<Policy>>(), [_local, _foreign, _shared]);
        SetupQueries(groups.As<IService<Group>>(), [_localGroup, _foreignGroup]);
        organizations.Setup(x => x.ContainsUserAsync(_orgId, _memberId)).ReturnsAsync(true);
        _guard = new IamPermissionGuard(policies.Object, groups.Object, organizations.Object);
    }

    private static void SetupQueries<T>(Mock<IService<T>> service, T[] items) where T : Domain.Bases.Entity
    {
        service.Setup(x => x.AnyAsync(It.IsAny<Expression<Func<T, bool>>>()))
            .ReturnsAsync((Expression<Func<T, bool>> match) => items.Any(match.Compile()));
        service.Setup(x => x.CountAsync(It.IsAny<Expression<Func<T, bool>>>()))
            .ReturnsAsync((Expression<Func<T, bool>> match) => items.LongCount(match.Compile()));
    }

    [Fact]
    public void EnsurePolicyEditable_RejectsSystemPolicies()
    {
        IamPermissionGuard.EnsurePolicyEditable(_local);

        var error = Assert.Throws<BusinessException>(() => IamPermissionGuard.EnsurePolicyEditable(_shared));
        Assert.Equal(ErrorCodes.CannotModifySysManagedPolicy, error.Message);
    }

    [Fact]
    public async Task EnsurePolicyAccessibleAsync_AllowsLocalAndSharedPoliciesOnly()
    {
        await _guard.EnsurePolicyAccessibleAsync(_orgId, _local.Id);
        await _guard.EnsurePolicyAccessibleAsync(_orgId, _shared.Id);
        await Assert.ThrowsAsync<ForbiddenException>(() => _guard.EnsurePolicyAccessibleAsync(_orgId, _foreign.Id));
    }

    [Fact]
    public async Task EnsureGroupAccessibleAsync_AllowsLocalGroupsOnly()
    {
        await _guard.EnsureGroupAccessibleAsync(_orgId, _localGroup.Id);
        await Assert.ThrowsAsync<ForbiddenException>(() => _guard.EnsureGroupAccessibleAsync(_orgId, _foreignGroup.Id));
    }

    [Fact]
    public async Task EnsureMemberInOrganizationAsync_RequiresMembership()
    {
        await _guard.EnsureMemberInOrganizationAsync(_orgId, _memberId);
        await Assert.ThrowsAsync<ForbiddenException>(() =>
            _guard.EnsureMemberInOrganizationAsync(_orgId, Guid.NewGuid()));
    }

    [Fact]
    public async Task EnsureMemberPolicyChangeAllowedAsync_RequiresMembershipAndAccessiblePolicy()
    {
        await _guard.EnsureMemberPolicyChangeAllowedAsync(_orgId, _memberId, _shared.Id);
        await Assert.ThrowsAsync<ForbiddenException>(() =>
            _guard.EnsureMemberPolicyChangeAllowedAsync(_orgId, _memberId, _foreign.Id));
        await Assert.ThrowsAsync<ForbiddenException>(() =>
            _guard.EnsureMemberPolicyChangeAllowedAsync(_orgId, Guid.NewGuid(), _local.Id));
    }

    [Fact]
    public async Task EnsureAssignmentsAllowedAsync_ChecksEveryDistinctPolicyAndGroup()
    {
        await _guard.EnsureAssignmentsAllowedAsync(
            _orgId, [_local.Id, _shared.Id, _local.Id], [_localGroup.Id, _localGroup.Id]);

        await Assert.ThrowsAsync<ForbiddenException>(() =>
            _guard.EnsureAssignmentsAllowedAsync(_orgId, [_local.Id, _foreign.Id], [_localGroup.Id]));
        await Assert.ThrowsAsync<ForbiddenException>(() =>
            _guard.EnsureAssignmentsAllowedAsync(_orgId, [_shared.Id], [_localGroup.Id, _foreignGroup.Id]));
    }
}
