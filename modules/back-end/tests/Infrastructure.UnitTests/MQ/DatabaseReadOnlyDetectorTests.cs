using Infrastructure.MQ;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;

namespace Infrastructure.UnitTests.MQ;

public class DatabaseReadOnlyDetectorTests
{
    private sealed class ManualTimeProvider : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => Now;
    }

    private readonly ManualTimeProvider _time = new();
    private readonly FakeLogger<DatabaseReadOnlyDetector> _logger = new();

    private DatabaseReadOnlyDetector CreateSut(Func<CancellationToken, Task<bool>>? probe) => new(probe, _time, _logger);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task IsReadOnlyAsync_ProbeAnswers_ReturnsTheAnswer(bool readOnly)
    {
        var sut = CreateSut(_ => Task.FromResult(readOnly));

        var result = await sut.IsReadOnlyAsync(CancellationToken.None);

        Assert.Equal(readOnly, result);
    }

    [Fact]
    public async Task IsReadOnlyAsync_WithinTheCacheWindow_ProbesOnce()
    {
        var probes = 0;
        var sut = CreateSut(_ =>
        {
            probes++;
            return Task.FromResult(true);
        });

        await sut.IsReadOnlyAsync(CancellationToken.None);
        _time.Now += DatabaseReadOnlyDetector.CacheFor - TimeSpan.FromSeconds(1);
        await sut.IsReadOnlyAsync(CancellationToken.None);

        Assert.Equal(1, probes);
    }

    [Fact]
    public async Task IsReadOnlyAsync_DatabaseBecomesWritable_ReturnsFalseOnceTheCacheExpires()
    {
        var readOnly = true;
        var sut = CreateSut(_ => Task.FromResult(readOnly));
        await sut.IsReadOnlyAsync(CancellationToken.None);

        readOnly = false;
        _time.Now += DatabaseReadOnlyDetector.CacheFor;
        var result = await sut.IsReadOnlyAsync(CancellationToken.None);

        Assert.False(result);
    }

    [Fact]
    public async Task IsReadOnlyAsync_ProbeThrows_ReturnsFalseAndLogsWarning()
    {
        var sut = CreateSut(_ => throw new InvalidOperationException("connection refused"));

        var result = await sut.IsReadOnlyAsync(CancellationToken.None);

        Assert.False(result);
        Assert.Equal(LogLevel.Warning, _logger.LatestRecord.Level);
    }

    [Fact]
    public async Task IsReadOnlyAsync_NoProbe_ReturnsFalse()
    {
        var sut = CreateSut(null);

        var result = await sut.IsReadOnlyAsync(CancellationToken.None);

        Assert.False(result);
    }

    [Fact]
    public async Task IsReadOnlyAsync_StateChanges_LogsOncePerChange()
    {
        var readOnly = true;
        var sut = CreateSut(_ => Task.FromResult(readOnly));

        await sut.IsReadOnlyAsync(CancellationToken.None);
        _time.Now += DatabaseReadOnlyDetector.CacheFor;
        await sut.IsReadOnlyAsync(CancellationToken.None);
        readOnly = false;
        _time.Now += DatabaseReadOnlyDetector.CacheFor;
        await sut.IsReadOnlyAsync(CancellationToken.None);

        var records = _logger.Collector.GetSnapshot();
        Assert.Equal(2, records.Count);
        Assert.Equal(LogLevel.Warning, records[0].Level);
        Assert.Equal(LogLevel.Information, records[1].Level);
    }
}
