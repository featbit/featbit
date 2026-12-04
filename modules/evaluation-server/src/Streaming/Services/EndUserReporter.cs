using Domain.EndUsers;
using Domain.Messages;
using Domain.Usages;

namespace Streaming.Services;

public class EndUserReporter(IMessageProducer producer, EndUserDeduplicator endUserDeduplicator) : IEndUserReporter
{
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
