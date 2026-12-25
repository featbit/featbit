using Application.Bases;
using Application.Bases.Exceptions;
using Application.Policies;
using Application.Services;
using Domain.Policies;

namespace Application.UnitTests.Handlers;

public class UpdatePolicySettingHandlerTests
{

    [Fact]
    public async Task Handle_SysManagedPolicy_ThrowsBusinessException()
    {
        var organizationId = Guid.NewGuid();
        var sysManaged = new Policy(organizationId, "n", "k", "d")
        {
            Id = Guid.NewGuid(),
            OrganizationId = null,
            Type = PolicyTypes.SysManaged
        };
        var service = new Mock<IPolicyService>();
        service.Setup(x => x.GetAsync(organizationId, sysManaged.Id)).ReturnsAsync(sysManaged);
        var sut = new UpdatePolicySettingHandler(service.Object, Mock.Of<Mediator.IPublisher>(), Mock.Of<Application.Users.ICurrentUser>());

        var ex = await Assert.ThrowsAsync<BusinessException>(
            async () => await sut.Handle(new UpdatePolicySetting
            {
                OrganizationId = organizationId,
                PolicyId = sysManaged.Id,
                Name = "x"
            }, CancellationToken.None));

        Assert.Equal(ErrorCodes.CannotModifySysManagedPolicy, ex.Message);
        service.Verify(x => x.UpdateAsync(It.IsAny<Policy>()), Times.Never);
    }

    [Fact]
    public async Task Handle_CustomerManaged_UpdatesPolicy()
    {
        var organizationId = Guid.NewGuid();
        var policy = new Policy(organizationId, "n", "k", "d") { Id = Guid.NewGuid() };
        var service = new Mock<IPolicyService>();
        service.Setup(x => x.GetAsync(organizationId, policy.Id)).ReturnsAsync(policy);
        var sut = new UpdatePolicySettingHandler(service.Object, Mock.Of<Mediator.IPublisher>(), Mock.Of<Application.Users.ICurrentUser>());

        var result = await sut.Handle(
            new UpdatePolicySetting
            {
                OrganizationId = organizationId,
                PolicyId = policy.Id,
                Name = "new-name",
                Description = "new-desc"
            },
            CancellationToken.None);

        Assert.Equal("new-name", policy.Name);
        Assert.Equal("new-desc", policy.Description);
        service.Verify(x => x.UpdateAsync(policy), Times.Once);
        Assert.NotNull(result);
    }
}
