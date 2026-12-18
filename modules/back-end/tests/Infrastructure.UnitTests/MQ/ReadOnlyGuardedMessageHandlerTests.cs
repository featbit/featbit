using Domain.Messages;
using Infrastructure.MQ;
using Moq;

namespace Infrastructure.UnitTests.MQ;

public class ReadOnlyGuardedMessageHandlerTests
{
    private readonly Mock<IMessageHandler> _inner = new();
    private readonly Mock<IDatabaseReadOnlyDetector> _detector = new();

    private ReadOnlyGuardedMessageHandler CreateSut(bool readOnly)
    {
        _inner.SetupGet(x => x.Topic).Returns(Topics.EndUser);
        _detector.Setup(x => x.IsReadOnlyAsync(It.IsAny<CancellationToken>())).ReturnsAsync(readOnly);
        return new ReadOnlyGuardedMessageHandler(_inner.Object, _detector.Object);
    }

    [Fact]
    public async Task HandleAsync_DatabaseIsReadOnly_SkipsTheInnerHandler()
    {
        var sut = CreateSut(readOnly: true);

        await sut.HandleAsync("{}");

        _inner.Verify(x => x.HandleAsync(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task HandleAsync_DatabaseIsWritable_CallsTheInnerHandler()
    {
        var sut = CreateSut(readOnly: false);

        await sut.HandleAsync("{}");

        _inner.Verify(x => x.HandleAsync("{}"), Times.Once);
    }

    [Fact]
    public void Topic_ReturnsTheInnerHandlersTopic()
    {
        var sut = CreateSut(readOnly: false);

        Assert.Equal(Topics.EndUser, sut.Topic);
    }
}
