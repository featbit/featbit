using System.Net.WebSockets;
using System.Text;
using Microsoft.Extensions.Logging.Testing;
using Moq;
using Streaming.Connections;
using Streaming.Messages;
using Streaming.UnitTests.Builders;

namespace Streaming.UnitTests.Messages;

public class MessageDispatcherTests
{
    private readonly Mock<WebSocket> _wsMock;
    private readonly ConnectionContext _connectionCtx;
    private readonly MessageDispatcher _dispatcher;
    private readonly FakeLogger<MessageDispatcher> _logger = new();

    private readonly byte[] _echoMessage = "{\"messageType\":\"echo\",\"data\":{\"value\":\"test\"}}"u8.ToArray();

    public MessageDispatcherTests()
    {
        _wsMock = new Mock<WebSocket>();

        // close after first dispatch
        _wsMock.SetupSequence(ws => ws.State)
            .Returns(WebSocketState.Open)
            .Returns(WebSocketState.Closed);

        // setup first 0 bytes read
        _wsMock
            .Setup(ws => ws.ReceiveAsync(It.IsAny<Memory<byte>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ValueWebSocketReceiveResult(0, WebSocketMessageType.Text, false));

        _connectionCtx = new ConnectionContextBuilder()
            .WithWebSocket(_wsMock.Object)
            .Build();

        _dispatcher = new MessageDispatcher([new EchoMessageHandler()], _logger);
    }

    [Fact]
    public async Task DispatchAsync_SingleFragmentEchoMessage_InvokesHandlerAndEchoes()
    {
        SetupReceive([_echoMessage]);

        await _dispatcher.DispatchAsync(_connectionCtx, CancellationToken.None);

        VerifyMessageEchoed();
    }

    [Fact]
    public async Task DispatchAsync_MultiFragmentEchoMessage_ReassemblesAndEchoes()
    {
        var firstHalf = _echoMessage.Take(_echoMessage.Length / 2).ToArray();
        var secondHalf = _echoMessage.Skip(_echoMessage.Length / 2).ToArray();

        SetupReceive([firstHalf, secondHalf]);

        await _dispatcher.DispatchAsync(_connectionCtx, CancellationToken.None);

        VerifyMessageEchoed();
    }

    [Fact]
    public async Task DispatchAsync_CloseMessage_LogsAndDoesNotInvokeHandler()
    {
        _wsMock
            .Setup(ws => ws.ReceiveAsync(It.IsAny<Memory<byte>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ValueWebSocketReceiveResult(0, WebSocketMessageType.Close, true));

        await _dispatcher.DispatchAsync(_connectionCtx, CancellationToken.None);

        Assert.Equal("Received close message", _logger.LatestRecord.Message);

        VerifyEchoHandlerNeverCalled();
    }

    [Fact]
    public async Task DispatchAsync_EmptyMessage_LogsAndDoesNotInvokeHandler()
    {
        _wsMock
            .Setup(ws => ws.ReceiveAsync(It.IsAny<Memory<byte>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ValueWebSocketReceiveResult(0, WebSocketMessageType.Text, true));

        await _dispatcher.DispatchAsync(_connectionCtx, CancellationToken.None);

        Assert.Equal("Received empty message", _logger.LatestRecord.Message);

        VerifyEchoHandlerNeverCalled();
    }

    [Fact]
    public async Task DispatchAsync_MessageAtFragmentLimit_ReassemblesAndEchoes()
    {
        var message = CreateEchoMessage(16 * 1024);
        SetupReceive(message.Chunk(2048).ToArray());

        await _dispatcher.DispatchAsync(_connectionCtx, CancellationToken.None);

        VerifyMessageEchoed(message);
        _wsMock.Verify(ws => ws.CloseOutputAsync(It.IsAny<WebSocketCloseStatus>(), It.IsAny<string>(),
            It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData(16 * 1024 + 1, 2048)]
    [InlineData(65, 8)]
    [InlineData(0, 0)]
    public async Task DispatchAsync_MessageExceedsFragmentLimit_ClosesConnectionWithoutHandlingMessage(int messageSize, int fragmentSize)
    {
        var state = WebSocketState.Open;
        _wsMock.Setup(ws => ws.State).Returns(() => state);
        _wsMock.Setup(ws => ws.CloseOutputAsync(WebSocketCloseStatus.MessageTooBig, "Too many message fragments",
                It.IsAny<CancellationToken>()))
            .Callback(() => state = WebSocketState.CloseSent)
            .Returns(Task.CompletedTask);

        var fragments = fragmentSize == 0
            ? Enumerable.Repeat(Array.Empty<byte>(), 8).Append(_echoMessage).ToArray()
            : CreateEchoMessage(messageSize).Chunk(fragmentSize).ToArray();
        SetupReceive(fragments);

        await _dispatcher.DispatchAsync(_connectionCtx, CancellationToken.None);

        Assert.Equal("Too many fragments for message", _logger.LatestRecord.Message);
        VerifyEchoHandlerNeverCalled();
        _wsMock.Verify(ws => ws.CloseOutputAsync(WebSocketCloseStatus.MessageTooBig, "Too many message fragments",
            It.IsAny<CancellationToken>()), Times.Once);
        // Stop reading at the limit if the message has not ended.
        _wsMock.Verify(ws => ws.ReceiveAsync(It.IsAny<ArraySegment<byte>>(), It.IsAny<CancellationToken>()),
            Times.Exactly(8));
    }

    [Fact]
    public async Task DispatchAsync_MessageExceedsFragmentLimitAndCloseFails_AbortsConnection()
    {
        var state = WebSocketState.Open;
        _wsMock.Setup(ws => ws.State).Returns(() => state);
        _wsMock.Setup(ws => ws.CloseOutputAsync(WebSocketCloseStatus.MessageTooBig, "Too many message fragments",
                It.IsAny<CancellationToken>()))
            .ThrowsAsync(new WebSocketException(WebSocketError.Faulted));
        _wsMock.Setup(ws => ws.Abort()).Callback(() => state = WebSocketState.Aborted);

        SetupReceive(CreateEchoMessage(16 * 1024 + 1).Chunk(2048).ToArray());

        await _dispatcher.DispatchAsync(_connectionCtx, CancellationToken.None);

        VerifyEchoHandlerNeverCalled();
        _wsMock.Verify(ws => ws.Abort(), Times.Once);
        Assert.Equal("Too many fragments for message", _logger.LatestRecord.Message);
    }

    [Fact]
    public async Task DispatchAsync_UnknownMessageType_LogsNoHandlerWarning()
    {
        var message = "{\"messageType\":\"unknown\",\"data\":{\"value\":\"test\"}}"u8.ToArray();

        SetupReceive([message]);

        await _dispatcher.DispatchAsync(_connectionCtx, CancellationToken.None);

        Assert.Equal("No handler for message type: unknown", _logger.LatestRecord.Message);

        VerifyEchoHandlerNeverCalled();
    }

    [Theory]
    [InlineData("")]
    [InlineData("hello world")]
    [InlineData("{\"messageType\":\"echo\",\"data\":{\"value\":\"test\"")]
    public async Task DispatchAsync_MalformedJsonMessage_LogsInvalidMessage(string message)
    {
        var bytes = Encoding.UTF8.GetBytes(message);

        SetupReceive([bytes]);

        await _dispatcher.DispatchAsync(_connectionCtx, CancellationToken.None);

        Assert.Equal($"Received invalid message: {message}", _logger.LatestRecord.Message);

        VerifyEchoHandlerNeverCalled();
    }

    private void SetupReceive(byte[][] expectedResults)
    {
        var sequence = new MockSequence();

        for (var i = 0; i < expectedResults.Length; i++)
        {
            var expectedResult = expectedResults[i];

            _wsMock.InSequence(sequence)
                .Setup(x => x.ReceiveAsync(It.IsAny<ArraySegment<byte>>(), It.IsAny<CancellationToken>()))
                .Callback((ArraySegment<byte> buffer, CancellationToken _) =>
                {
                    var src = new ArraySegment<byte>(expectedResult);
                    src.CopyTo(buffer);
                })
                .ReturnsAsync(new WebSocketReceiveResult(
                    expectedResult.Length,
                    WebSocketMessageType.Text,
                    i == expectedResults.Length - 1)
                );
        }
    }

    private static byte[] CreateEchoMessage(int messageSize)
    {
        const string prefix = "{\"messageType\":\"echo\",\"data\":{\"value\":\"";
        const string suffix = "\"}}";
        return Encoding.UTF8.GetBytes(prefix + new string('a', messageSize - prefix.Length - suffix.Length) + suffix);
    }

    private void VerifyMessageEchoed(byte[]? message = null)
    {
        message ??= _echoMessage;
        _wsMock.Verify(
            x => x.SendAsync(
                It.Is<ArraySegment<byte>>(y => y.SequenceEqual(message)),
                WebSocketMessageType.Text, true, It.IsAny<CancellationToken>()
            ), Times.Once
        );
    }

    private void VerifyEchoHandlerNeverCalled()
    {
        _wsMock.Verify(
            x => x.SendAsync(
                It.IsAny<ArraySegment<byte>>(),
                WebSocketMessageType.Text, true, It.IsAny<CancellationToken>()
            ), Times.Never
        );
    }
}
