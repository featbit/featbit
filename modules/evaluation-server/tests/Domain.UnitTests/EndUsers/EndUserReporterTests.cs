using Domain.EndUsers;
using Domain.Messages;
using Domain.Usages;
using Moq;

namespace Domain.UnitTests.EndUsers;

public class EndUserReporterTests
{
    [Fact]
    public async Task ReportAsync_RepeatedUser_DeduplicatesProfileButReportsMauOnEveryCall()
    {
        var envId = Guid.NewGuid();
        var user = new EndUser { KeyId = "user-a", Name = "User A" };
        var producer = new Mock<IMessageProducer>();
        using var deduplicator = new EndUserDeduplicator();
        var reporter = new EndUserReporter(producer.Object, deduplicator);

        await reporter.ReportAsync(envId, user);
        await reporter.ReportAsync(envId, user);

        producer.Verify(p => p.PublishAsync(Topics.EndUser, It.Is<EndUserMessage>(u =>
            u.EnvId == envId && u.KeyId == user.KeyId && u.Name == user.Name)), Times.Once);
        producer.Verify(p => p.PublishAsync(Topics.Usage, It.Is<InsightUsage>(u =>
            u.EnvId == envId && u.EndUsers.Count == 1 && u.EndUsers.Contains(user.KeyId) &&
            u.FlagEvaluations == 0 && u.CustomMetrics == 0)), Times.Exactly(2));
        producer.VerifyNoOtherCalls();
    }
}
