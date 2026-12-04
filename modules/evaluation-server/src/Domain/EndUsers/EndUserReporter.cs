using Domain.Messages;
using Domain.Usages;

namespace Domain.EndUsers;

public class EndUserReporter(IMessageProducer producer, EndUserDeduplicator endUserDeduplicator)
{
    /// <summary>
    /// Publishes the end user's profile subject to short-term deduplication, and publishes
    /// usage for MAU tracking on every call. Monthly user deduplication is handled downstream.
    /// </summary>
    public async Task ReportAsync(Guid envId, EndUser user)
    {
        var reportEndUser = endUserDeduplicator.TryMarkAsReported(envId, user.KeyId)
            ? producer.PublishAsync(Topics.EndUser, new EndUserMessage(envId, user))
            : Task.CompletedTask;

        var usage = new InsightUsage(envId);
        usage.AddUser(user.KeyId);

        await Task.WhenAll(reportEndUser, producer.PublishAsync(Topics.Usage, usage));
    }
}
