using Domain.ReleaseHealth;

namespace Domain.UnitTests.ReleaseHealth;

public class MetricSnapshotTests
{
    private static DateTime At(string time) => DateTime.Parse($"2026-12-23T{time}Z").ToUniversalTime();

    private static MetricSnapshot Snapshot(string queriedAt, params (string Time, double Value)[] points) =>
        new(Guid.NewGuid(), At(queriedAt), null, points.Select(x => new MetricPoint(At(x.Time), x.Value)).ToList());

    [Fact]
    public void MergePoints_ReturnsEachTimeOnce_AndTheLaterQueryWins()
    {
        var earlier = Snapshot("10:01:05", ("09:59:00", 1), ("10:00:00", 2), ("10:01:00", 3));
        var later = Snapshot("10:02:05", ("10:00:00", 20), ("10:02:00", 40));
        var failed = new MetricSnapshot(Guid.NewGuid(), At("10:03:05"), "Timeout", []);

        var points = MetricSnapshot.MergePoints([failed, later, earlier], At("09:00:00"), At("11:00:00"));

        // the later query has no point for 10:01, so the earlier one is kept
        Assert.Equal(
            [
                new MetricPoint(At("09:59:00"), 1),
                new MetricPoint(At("10:00:00"), 20),
                new MetricPoint(At("10:01:00"), 3),
                new MetricPoint(At("10:02:00"), 40)
            ],
            points
        );
    }

    [Fact]
    public void MergePoints_IncludesBothEndsOfTheRange()
    {
        var snapshot = Snapshot("10:04:05", ("10:00:00", 1), ("10:01:00", 2), ("10:02:00", 3), ("10:03:00", 4));

        var points = MetricSnapshot.MergePoints([snapshot], At("10:01:00"), At("10:02:00"));

        Assert.Equal([2, 3], points.Select(x => x.Value));
    }

    [Fact]
    public void MaxPointAge_CoversTheEarliestPointOfAQuery()
    {
        // KQL has the largest rounding: the start goes down to the full hour
        var query = new QueryConfiguration { AzureMonitor = new AzureMonitorQuery { Kql = "requests" } };
        var binding = new MetricSourceBinding(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), query, revision: 1);

        var start = binding.GetQueryStart(At("10:59:59"), lastSucceededAt: null);

        Assert.True(At("10:59:59") - start < MetricSnapshot.MaxPointAge);
    }
}
