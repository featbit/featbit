using Application.Segments;
using Application.Services;
using Application.Users;
using Domain.AuditLogs;
using Domain.Policies;
using Domain.Resources;
using Domain.Segments;
using Domain.Targeting;
using Mediator;
using Microsoft.AspNetCore.JsonPatch.SystemTextJson;
using Microsoft.AspNetCore.JsonPatch.SystemTextJson.Operations;

namespace Application.UnitTests.Handlers;

public class PatchSegmentHandlerTests
{
    private static readonly Guid OrganizationId = Guid.NewGuid();
    private static Segment NewSegment() => new(
        workspaceId: Guid.NewGuid(),
        envId: Guid.NewGuid(),
        name: "seg",
        key: "seg",
        type: SegmentType.EnvironmentSpecific,
        scopes: Array.Empty<string>(),
        included: new[] { "user-1" },
        excluded: Array.Empty<string>(),
        rules: new List<MatchRule>(),
        description: "desc");

    private static PolicyStatement[] AllowAll() =>
    [
        new PolicyStatement
        {
            Effect = EffectType.Allow,
            Actions = new[] { "*" },
            Resources = new[] { "*" }
        }
    ];

    private static Mock<IPermissionTargetResolver> CreateTargetResolverMock()
    {
        var mock = new Mock<IPermissionTargetResolver>();
        mock.Setup(x => x.ResolveSegmentAsync(It.IsAny<Guid>(), It.IsAny<Guid>())).ReturnsAsync(new PermissionTarget("segment/*", OrganizationId));
        return mock;
    }

    [Fact]
    public async Task Handle_NonTargetingPatch_AppliesAndPublishesAsNonTargetingChange()
    {
        var segment = NewSegment();
        var service = new Mock<ISegmentService>();
        service.Setup(x => x.GetAsync(It.IsAny<Guid>())).ReturnsAsync(segment);
        var currentUser = new Mock<ICurrentUser>();
        var operatorId = Guid.NewGuid();
        currentUser.SetupGet(x => x.Id).Returns(operatorId);
        var publisher = new Mock<IPublisher>();
        var sut = new PatchSegmentHandler(service.Object, new SegmentPermissionGuard(CreateTargetResolverMock().Object), currentUser.Object, publisher.Object);

        var patch = new JsonPatchDocument<Segment>();
        patch.Replace(x => x.Description, "patched");
        var request = new PatchSegment { OrgId = OrganizationId, EnvId = segment.EnvId, Id = segment.Id, Patch = patch, Permissions = AllowAll() };

        var result = await sut.Handle(request, CancellationToken.None);

        Assert.True(result.Success);
        Assert.Equal("patched", segment.Description);
        service.Verify(x => x.UpdateAsync(segment), Times.Once);
        publisher.Verify(x => x.Publish(
            It.Is<OnSegmentChange>(n =>
                n.Operation == Operations.Update &&
                n.OperatorId == operatorId &&
                n.IsTargetingChange == false),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handle_TargetingPatch_FlagsIsTargetingChange()
    {
        var segment = NewSegment();
        var service = new Mock<ISegmentService>();
        service.Setup(x => x.GetAsync(It.IsAny<Guid>())).ReturnsAsync(segment);
        var publisher = new Mock<IPublisher>();
        var sut = new PatchSegmentHandler(service.Object, new SegmentPermissionGuard(CreateTargetResolverMock().Object), Mock.Of<ICurrentUser>(), publisher.Object);

        var patch = new JsonPatchDocument<Segment>();
        patch.Replace(x => x.Included, new[] { "user-1", "user-2" });
        var request = new PatchSegment { OrgId = OrganizationId, EnvId = segment.EnvId, Id = segment.Id, Patch = patch, Permissions = AllowAll() };

        var result = await sut.Handle(request, CancellationToken.None);

        Assert.True(result.Success);
        publisher.Verify(x => x.Publish(
            It.Is<OnSegmentChange>(n => n.IsTargetingChange == true),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handle_MissingArrayItem_ReturnsFailureWithoutPersisting()
    {
        var segment = NewSegment();
        var service = new Mock<ISegmentService>();
        service.Setup(x => x.GetAsync(It.IsAny<Guid>())).ReturnsAsync(segment);
        var publisher = new Mock<IPublisher>();
        var sut = new PatchSegmentHandler(service.Object, new SegmentPermissionGuard(Mock.Of<IPermissionTargetResolver>()), Mock.Of<ICurrentUser>(), publisher.Object);

        var patch = new JsonPatchDocument<Segment>();
        patch.Operations.Add(new Operation<Segment>
        {
            op = "remove",
            path = "/rules/0"
        });
        var request = new PatchSegment { OrgId = OrganizationId, EnvId = segment.EnvId, Id = segment.Id, Patch = patch };

        var result = await sut.Handle(request, CancellationToken.None);

        Assert.False(result.Success);
        Assert.False(string.IsNullOrWhiteSpace(result.Message));
        service.Verify(x => x.UpdateAsync(It.IsAny<Segment>()), Times.Never);
        publisher.Verify(
            x => x.Publish(It.IsAny<OnSegmentChange>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task Handle_InvalidSemVerPatch_ReturnsFailureWithoutPersistingOrPublishing()
    {
        var segment = NewSegment();
        var service = new Mock<ISegmentService>();
        service.Setup(x => x.GetAsync(It.IsAny<Guid>())).ReturnsAsync(segment);
        var publisher = new Mock<IPublisher>();
        // Invalid conditions must return before permission checking.
        var sut = new PatchSegmentHandler(service.Object, null!, Mock.Of<ICurrentUser>(), publisher.Object);
        var patch = new JsonPatchDocument<Segment>();
        patch.Replace(x => x.Rules, new List<MatchRule>
        {
            new() { Id = "rule", Conditions = [new Condition { Id = "condition", Property = "version", Op = "SemVerBiggerThan", Value = "bad" }] }
        });
        var result = await sut.Handle(new PatchSegment { Patch = patch }, CancellationToken.None);

        Assert.False(result.Success);
        Assert.StartsWith("rules[0].conditions[0].value: Invalid semantic version.", result.Message);
        service.Verify(x => x.UpdateAsync(It.IsAny<Segment>()), Times.Never);
        publisher.Verify(
            x => x.Publish(It.IsAny<OnSegmentChange>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }
}
