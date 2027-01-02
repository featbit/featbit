using Application.ReleaseHealth;
using Domain.AuditLogs;
using Domain.ReleaseHealth;

namespace Application.UnitTests.ReleaseHealth;

public class AuditLogKeywordTests : AuditLogTestBase
{
    // An emoji takes two characters.
    private const string Emoji = "\ud83d\ude00";

    [Theory]
    [InlineData(600, "", 512)]
    [InlineData(510, Emoji, 512)] // Both characters of the emoji fit.
    [InlineData(511, Emoji, 511)] // Only the first character of the emoji would fit.
    public void LongKeyword_IsCutButNotInsideAnEmoji(int letters, string end, int expectedLength)
    {
        Metric.Name = new string('n', letters) + end;
        var snapshot = new MetricAuditSnapshot(Metric);
        var notification = new OnReleaseHealthChanged(
            WorkspaceId, OrgId, ProjectId, AuditLogRefTypes.ReleaseMetric, Operations.Create, snapshot,
            new DataChange(null).To(snapshot), User.Id);

        var log = notification.GetAuditLog();

        Assert.Equal(Metric.Name[..expectedLength], log!.Keyword);
    }
}
