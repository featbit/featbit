using Domain.Messages;
using Domain.Usages;
using Microsoft.Extensions.Logging;

namespace Domain.EndUsers;

public class EndUserReporter(
    IMessageProducer producer,
    EndUserDeduplicator endUserDeduplicator,
    ILogger<EndUserReporter> logger)
{
    /// <summary>
    /// Publishes the end user's profile subject to short-term deduplication, and publishes
    /// usage for MAU tracking on every call. Monthly user deduplication is handled downstream.
    /// May be called without awaiting; reporting failures are caught and logged.
    /// </summary>
    public async Task ReportAsync(Guid envId, EndUser user)
    {
        try
        {
            var reportEndUser = endUserDeduplicator.TryMarkAsReported(envId, user.KeyId)
                ? producer.PublishAsync(Topics.EndUser, new EndUserMessage(envId, user))
                : Task.CompletedTask;

            var usage = new InsightUsage(envId);
            usage.AddUser(user.KeyId);

            await Task.WhenAll(reportEndUser, producer.PublishAsync(Topics.Usage, usage));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to report end user for environment {EnvId}.", envId);
        }
    }
}
