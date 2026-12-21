using Infrastructure.Persistence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace Infrastructure.MQ;

/// <summary>
/// Tells whether the database refuses writes, for example a PostgreSQL streaming replica
/// or a database whose transactions default to read-only.
/// </summary>
public interface IDatabaseReadOnlyDetector
{
    ValueTask<bool> IsReadOnlyAsync(CancellationToken cancellationToken);
}

/// <summary>
/// Asks the database at most once per <see cref="CacheFor"/>, so a promotion to read-write is picked up
/// without a restart. A failed check counts as writable, so writes are attempted as they would be without
/// the detector. The probe is only enabled when DbProvider is Postgres.
/// </summary>
public sealed partial class DatabaseReadOnlyDetector(
    Func<CancellationToken, Task<bool>>? probe,
    TimeProvider timeProvider,
    ILogger<DatabaseReadOnlyDetector> logger) : IDatabaseReadOnlyDetector
{
    public static readonly TimeSpan CacheFor = TimeSpan.FromSeconds(30);

    public const string PostgresProbeSql =
        "select pg_is_in_recovery() or current_setting('transaction_read_only') = 'on'";

    private readonly SemaphoreSlim _refreshLock = new(1, 1);
    private volatile CacheEntry _cache = new(false, DateTimeOffset.MinValue);

    private sealed record CacheEntry(bool ReadOnly, DateTimeOffset ExpiresAt);

    public static DatabaseReadOnlyDetector Create(IServiceProvider services, IConfiguration configuration)
    {
        var dataSource = configuration.GetDbProvider().Name == DbProvider.Postgres
            ? services.GetRequiredService<NpgsqlDataSource>()
            : null;
        Func<CancellationToken, Task<bool>>? probe = dataSource is null
            ? null
            : async cancellationToken =>
            {
                await using var command = dataSource.CreateCommand(PostgresProbeSql);
                return (bool)(await command.ExecuteScalarAsync(cancellationToken))!;
            };

        return new DatabaseReadOnlyDetector(
            probe,
            services.GetService<TimeProvider>() ?? TimeProvider.System,
            services.GetRequiredService<ILogger<DatabaseReadOnlyDetector>>()
        );
    }

    public async ValueTask<bool> IsReadOnlyAsync(CancellationToken cancellationToken)
    {
        if (probe is null)
        {
            return false;
        }

        var cache = _cache;
        if (timeProvider.GetUtcNow() < cache.ExpiresAt)
        {
            return cache.ReadOnly;
        }

        await _refreshLock.WaitAsync(cancellationToken);
        try
        {
            cache = _cache;
            if (timeProvider.GetUtcNow() < cache.ExpiresAt)
            {
                return cache.ReadOnly;
            }

            bool readOnly;
            try
            {
                readOnly = await probe(cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                Log.CheckFailed(logger, ex);
                readOnly = false;
            }

            _cache = new CacheEntry(readOnly, timeProvider.GetUtcNow() + CacheFor);

            if (readOnly && !cache.ReadOnly)
            {
                Log.BecameReadOnly(logger);
            }
            else if (!readOnly && cache.ReadOnly)
            {
                Log.BecameWritable(logger);
            }

            return readOnly;
        }
        finally
        {
            _refreshLock.Release();
        }
    }

    private static partial class Log
    {
        [LoggerMessage(1, LogLevel.Warning,
            "The database is read-only; skipping messages that write to it until it becomes writable.")]
        public static partial void BecameReadOnly(ILogger logger);

        [LoggerMessage(2, LogLevel.Information,
            "The database is writable again; resuming messages that write to it.")]
        public static partial void BecameWritable(ILogger logger);

        [LoggerMessage(3, LogLevel.Warning,
            "Could not check whether the database is read-only; handling messages as usual.")]
        public static partial void CheckFailed(ILogger logger, Exception exception);
    }
}
