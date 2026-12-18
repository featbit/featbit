using Domain.Messages;

namespace Infrastructure.MQ;

/// <summary>
/// Skips a message, without an error, while the database is read-only. The consumer still moves past it,
/// as it does after a failed write, so nothing backs up. In a multi-datacenter deployment the instance
/// whose database is writable handles the same message.
/// </summary>
public sealed class ReadOnlyGuardedMessageHandler(IMessageHandler inner, IDatabaseReadOnlyDetector detector)
    : IMessageHandler
{
    public IMessageHandler Inner => inner;

    public string Topic => inner.Topic;

    public async Task HandleAsync(string message)
    {
        if (await detector.IsReadOnlyAsync(CancellationToken.None))
        {
            return;
        }

        await inner.HandleAsync(message);
    }
}
