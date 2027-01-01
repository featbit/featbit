using Api.Authorization;
using Api.Mcp;
using Application.Bases.Models;
using Application.Experiments.ExperimentLayers;
using Application.Experiments.ExperimentMetrics;
using Application.Services;
using Mediator;
using Microsoft.AspNetCore.Http;
using Moq;

namespace Api.UnitTests.Mcp;

public class ExperimentListMcpToolsTests
{
    private readonly Mock<ISender> _sender = new();
    private readonly Mock<IExperimentService> _experimentService = new();
    private readonly Mock<IPermissionChecker> _permissionChecker = new();
    private readonly HttpContextAccessor _accessor = new() { HttpContext = new DefaultHttpContext() };

    public ExperimentListMcpToolsTests()
    {
        _experimentService.Setup(x => x.GetEnvIdAsync(It.IsAny<Guid>())).ReturnsAsync(Guid.NewGuid());
        _permissionChecker
            .Setup(x => x.IsGrantedAsync(It.IsAny<HttpContext>(), It.IsAny<PermissionRequirement>()))
            .ReturnsAsync(true);
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(2, 1)]
    [InlineData(0, 0)]
    public async Task ListMetrics_ConvertsOneBasedPageIndex(int pageIndex, int expected)
    {
        var tools = new ExperimentMetricMcpTools(
            _sender.Object, _experimentService.Object, _accessor, _permissionChecker.Object);

        await tools.ListMetrics(Guid.NewGuid(), pageIndex: pageIndex);

        _sender.Verify(x => x.Send(
            It.Is<GetExperimentMetricList>(q => q.Filter.PageIndex == expected),
            It.IsAny<CancellationToken>()));
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(2, 1)]
    [InlineData(0, 0)]
    public async Task ListLayers_ConvertsOneBasedPageIndex(int pageIndex, int expected)
    {
        var tools = new ExperimentLayerMcpTools(
            _sender.Object, _experimentService.Object, _accessor, _permissionChecker.Object);

        await tools.ListLayers(Guid.NewGuid(), pageIndex: pageIndex);

        _sender.Verify(x => x.Send(
            It.Is<GetExperimentLayerList>(q => q.Filter.PageIndex == expected),
            It.IsAny<CancellationToken>()));
    }
}
