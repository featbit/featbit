using Domain.ReleaseHealth;

namespace Domain.UnitTests.ReleaseHealth;

public class MetricMonitorTests
{
    [Fact]
    public void Resume_WhenNotPaused_KeepsTheTime()
    {
        var updatedAt = new DateTime(2026, 12, 23, 8, 0, 0, DateTimeKind.Utc);
        var monitor = new MetricMonitor { UpdatedAt = updatedAt };

        monitor.Resume();

        Assert.False(monitor.IsPaused);
        Assert.Equal(updatedAt, monitor.UpdatedAt);
    }
}
