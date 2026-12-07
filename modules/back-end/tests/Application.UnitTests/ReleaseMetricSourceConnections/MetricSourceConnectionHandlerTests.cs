using System.Text.Json;
using Application.Bases.Exceptions;
using Application.ReleaseMetricSourceConnections;
using Application.Services;
using Domain.ReleaseMetricSourceConnections;

namespace Application.UnitTests.ReleaseMetricSourceConnections;

public class MetricSourceConnectionHandlerTests
{
    private static readonly Guid EnvId = Guid.NewGuid();

    private static JsonElement Json(string json) => JsonDocument.Parse(json).RootElement;

    private static ReleaseMetricSourceConnection NewConnection() => new(
        EnvId,
        "Prometheus",
        MetricSourceProviderTypes.PrometheusCompatible,
        new ReleaseMetricSourceConnectionSettings(
            Json("""{"endpoint":"https://prometheus.example.com"}"""),
            Json("""{"type":"none"}""")
        )
    );

    [Fact]
    public async Task Create_AddsTrimmedConnectionToRouteEnvironment()
    {
        var service = new Mock<IReleaseMetricSourceConnectionService>();
        var handler = new CreateMetricSourceConnectionHandler(service.Object);
        var request = new CreateMetricSourceConnection(EnvId, new MetricSourceConnectionPayload
        {
            Name = "  Prometheus  ",
            ProviderType = MetricSourceProviderTypes.PrometheusCompatible,
            ProviderConfig = Json("""{"endpoint":"https://prometheus.example.com"}"""),
            Authentication = Json("""{"type":"none"}""")
        });

        var vm = await handler.Handle(request, CancellationToken.None);

        service.Verify(x => x.AddOneAsync(It.Is<ReleaseMetricSourceConnection>(c =>
            c.EnvId == EnvId &&
            c.Name == "Prometheus" &&
            c.ProtectedCredential == null &&
            !c.IsDeleted)), Times.Once);
        Assert.Equal(EnvId, vm.EnvId);
        Assert.Equal("Prometheus", vm.Name);
        Assert.Equal("https://prometheus.example.com", vm.ProviderConfig.GetProperty("endpoint").GetString());
    }

    [Fact]
    public async Task Update_ReplacesNameProviderAndSettings()
    {
        var connection = NewConnection();
        var service = new Mock<IReleaseMetricSourceConnectionService>();
        service.Setup(x => x.GetAsync(EnvId, connection.Id)).ReturnsAsync(connection);
        var handler = new UpdateMetricSourceConnectionHandler(service.Object);
        var request = new UpdateMetricSourceConnection(EnvId, connection.Id, new MetricSourceConnectionPayload
        {
            Name = "Azure",
            ProviderType = MetricSourceProviderTypes.AzureMonitor,
            ProviderConfig = Json("""{"workspaceId":"ws-1"}"""),
            Authentication = Json("""{"mode":"managed-identity"}""")
        });

        var vm = await handler.Handle(request, CancellationToken.None);

        service.Verify(x => x.UpdateAsync(connection), Times.Once);
        Assert.Equal("Azure", vm.Name);
        Assert.Equal(MetricSourceProviderTypes.AzureMonitor, vm.ProviderType);
        Assert.Equal("ws-1", vm.ProviderConfig.GetProperty("workspaceId").GetString());
    }

    [Fact]
    public async Task Delete_SoftDeletesConnection()
    {
        var connection = NewConnection();
        var service = new Mock<IReleaseMetricSourceConnectionService>();
        service.Setup(x => x.GetAsync(EnvId, connection.Id)).ReturnsAsync(connection);
        var handler = new DeleteMetricSourceConnectionHandler(service.Object);

        var success = await handler.Handle(
            new DeleteMetricSourceConnection { EnvId = EnvId, Id = connection.Id },
            CancellationToken.None
        );

        Assert.True(success);
        Assert.True(connection.IsDeleted);
        service.Verify(x => x.UpdateAsync(connection), Times.Once);
        service.Verify(x => x.DeleteOneAsync(It.IsAny<Guid>()), Times.Never);
    }

    [Fact]
    public async Task Get_MissingConnection_PropagatesNotFound()
    {
        var id = Guid.NewGuid();
        var service = new Mock<IReleaseMetricSourceConnectionService>();
        service.Setup(x => x.GetAsync(EnvId, id))
            .ThrowsAsync(new EntityNotFoundException(nameof(ReleaseMetricSourceConnection), id.ToString()));
        var handler = new GetMetricSourceConnectionHandler(service.Object);

        await Assert.ThrowsAsync<EntityNotFoundException>(async () =>
            await handler.Handle(new GetMetricSourceConnection { EnvId = EnvId, Id = id }, CancellationToken.None));
    }

    [Fact]
    public async Task GetList_MapsConnectionsToViewModels()
    {
        var connection = NewConnection();
        var service = new Mock<IReleaseMetricSourceConnectionService>();
        service.Setup(x => x.GetListAsync(EnvId)).ReturnsAsync([connection]);
        var handler = new GetMetricSourceConnectionsHandler(service.Object);

        var vms = await handler.Handle(new GetMetricSourceConnections { EnvId = EnvId }, CancellationToken.None);

        var vm = Assert.Single(vms);
        Assert.Equal(connection.Id, vm.Id);
        Assert.Equal(connection.Name, vm.Name);
    }
}
