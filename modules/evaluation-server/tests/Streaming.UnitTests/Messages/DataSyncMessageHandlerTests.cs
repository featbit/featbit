using System.Text.Json;
using Domain.EndUsers;
using Domain.Messages;
using Domain.Usages;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Streaming.Connections;
using Streaming.Messages;
using Streaming.Services;
using Streaming.UnitTests.Builders;

namespace Streaming.UnitTests.Messages;

public class DataSyncMessageHandlerTests
{
    [Fact]
    public async Task ClientSync_AttachesUserAndReportsEndUserAndMau()
    {
        var connection = new ConnectionContextBuilder().WithType(ConnectionType.Client).Build();
        var producer = new Mock<IMessageProducer>();
        var service = new Mock<IDataSyncService>();
        service.Setup(s => s.GetPayloadAsync(connection, It.IsAny<JsonElement>())).ReturnsAsync(new { });

        using var deduplicator = new EndUserDeduplicator();
        var endUserReporter = new EndUserReporter(producer.Object, deduplicator, NullLogger<EndUserReporter>.Instance);

        var handler = new DataSyncMessageHandler(endUserReporter, service.Object);
        foreach (var key in new[] { "user-a", "user-b" })
        {
            var data = JsonSerializer.SerializeToElement(new { user = new { keyId = key }, timestamp = 0 });
            await handler.HandleAsync(new MessageContext(connection, data, CancellationToken.None));
            Assert.Equal(key, connection.Connection.User!.KeyId);
            producer.Verify(p => p.PublishAsync(Topics.EndUser, It.Is<EndUserMessage>(u =>
                u.EnvId == connection.Connection.EnvId && u.KeyId == key)), Times.Once);
            producer.Verify(p => p.PublishAsync(Topics.Usage, It.Is<InsightUsage>(u =>
                u.EnvId == connection.Connection.EnvId && u.EndUsers.Count == 1 && u.EndUsers.Contains(key) &&
                u.FlagEvaluations == 0 && u.CustomMetrics == 0)), Times.Once);
        }

        producer.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData(ConnectionType.Server)]
    [InlineData(ConnectionType.RelayProxy)]
    public async Task NonClientSync_DoesNotReportEndUserOrMau(string type)
    {
        var connection = new ConnectionContextBuilder().WithType(type).Build();
        var producer = new Mock<IMessageProducer>();
        var service = new Mock<IDataSyncService>();
        service.Setup(s => s.GetPayloadAsync(connection, It.IsAny<JsonElement>())).ReturnsAsync(new { });

        using var deduplicator = new EndUserDeduplicator();
        var endUserReporter = new EndUserReporter(producer.Object, deduplicator, NullLogger<EndUserReporter>.Instance);

        var handler = new DataSyncMessageHandler(endUserReporter, service.Object);
        var data = JsonSerializer.SerializeToElement(new { timestamp = 0 });
        await handler.HandleAsync(new MessageContext(connection, data, CancellationToken.None));

        producer.VerifyNoOtherCalls();
    }
}
