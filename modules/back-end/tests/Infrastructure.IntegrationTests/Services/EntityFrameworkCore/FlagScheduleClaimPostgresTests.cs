using Domain.FlagSchedules;
using Infrastructure.IntegrationTests.Fixtures;
using Infrastructure.Persistence.EntityFrameworkCore;
using Infrastructure.Services.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.IntegrationTests.Services.EntityFrameworkCore;

/// <summary>
/// #1160 acceptance: the schedule claim is owned through a token stamped by the
/// same conditional UPDATE that flips PendingExecution to Applying. Two racing
/// callers yield exactly one winner, and a stale owner's release with a taken-over
/// claim token leaves the newer worker's claim intact.
///
/// Integration test against a real Postgres Testcontainers instance; mirrors the
/// production data source setup (dynamic JSON + snake_case naming convention).
/// </summary>
[Collection(PostgresCollection.Name)]
public sealed class FlagScheduleClaimPostgresTests : IntegrationTestBase, IAsyncLifetime
{
    private readonly PostgresFixture _fixture;

    public FlagScheduleClaimPostgresTests(PostgresFixture fixture)
    {
        _fixture = fixture;
    }

    private readonly string _dbName = $"flag_schedule_claim_{Guid.NewGuid():N}";
    private string _connectionString = null!;
    private Npgsql.NpgsqlDataSource _dataSource = null!;

    public async ValueTask InitializeAsync()
    {
        if (!DockerAvailability.IsAvailable)
        {
            return;
        }

        _connectionString = new Npgsql.NpgsqlConnectionStringBuilder(_fixture.ConnectionString)
        {
            Database = _dbName
        }.ConnectionString;

        var dataSourceBuilder = new Npgsql.NpgsqlDataSourceBuilder(_connectionString);
        dataSourceBuilder.EnableDynamicJson();
        _dataSource = dataSourceBuilder.Build();

        await using var dbContext = new AppDbContext(CreateOptions());
        await dbContext.Database.EnsureDeletedAsync();
        await dbContext.Database.EnsureCreatedAsync();
    }

    public async ValueTask DisposeAsync()
    {
        if (_dataSource != null!)
        {
            await using var dbContext = new AppDbContext(CreateOptions());
            await dbContext.Database.EnsureDeletedAsync();

            await _dataSource.DisposeAsync();
        }
    }

    private DbContextOptions<AppDbContext> CreateOptions()
    {
        return new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(_dataSource)
            .UseSnakeCaseNamingConvention()
            .Options;
    }

    private FlagSchedule CreatePendingSchedule()
    {
        return new FlagSchedule(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            FlagScheduleStatus.PendingExecution, "claim race",
            DateTime.UtcNow.AddMinutes(-1), Guid.NewGuid(), null);
    }

    [DockerFact]
    public async Task OnlyOneRacingCallerWinsTheClaim()
    {
        var schedule = CreatePendingSchedule();
        await using (var seedContext = new AppDbContext(CreateOptions()))
        {
            await seedContext.Set<FlagSchedule>().AddAsync(schedule);
            await seedContext.SaveChangesAsync();
        }

        // Two independent service instances poll the same due schedule.
        var serviceA = new FlagScheduleService(new AppDbContext(CreateOptions()));
        var serviceB = new FlagScheduleService(new AppDbContext(CreateOptions()));

        var tokens = await Task.WhenAll(
            serviceA.TryClaimPendingScheduleAsync(schedule.Id),
            serviceB.TryClaimPendingScheduleAsync(schedule.Id));

        Assert.Single(tokens.Where(token => token is not null));
    }

    [DockerFact]
    public async Task StaleOwnerCannotReleaseNewerWorkersClaim()
    {
        var schedule = CreatePendingSchedule();
        await using (var seedContext = new AppDbContext(CreateOptions()))
        {
            await seedContext.Set<FlagSchedule>().AddAsync(schedule);
            await seedContext.SaveChangesAsync();
        }

        var staleOwner = new FlagScheduleService(new AppDbContext(CreateOptions()));
        var staleToken = await staleOwner.TryClaimPendingScheduleAsync(schedule.Id);
        Assert.NotNull(staleToken);

        // Backdate the claim so the sweep's strict UpdatedAt < staleBefore
        // comparison matches it regardless of clock resolution: a claim
        // stamped in the same tick as the sweep would not look stale.
        var claimedSchedule = await staleOwner.GetAsync(schedule.Id);
        claimedSchedule.UpdatedAt = DateTime.UtcNow.AddMinutes(-10);
        await staleOwner.UpdateAsync(claimedSchedule);

        // The stale claim is taken over: it goes back to pending and a newer
        // worker claims it with its own token.
        await staleOwner.ReleaseStaleClaimsAsync(TimeSpan.Zero);
        var newerOwner = new FlagScheduleService(new AppDbContext(CreateOptions()));
        var newerToken = await newerOwner.TryClaimPendingScheduleAsync(schedule.Id);
        Assert.NotNull(newerToken);
        Assert.NotEqual(staleToken, newerToken);

        // The stale owner tries to release with its expired token: the newer
        // worker's claim must survive.
        await staleOwner.ReleaseClaimedScheduleAsync(schedule.Id, staleToken.Value);

        await using var verifyContext = new AppDbContext(CreateOptions());
        var claimed = await verifyContext.Set<FlagSchedule>().SingleAsync(x => x.Id == schedule.Id);
        Assert.Equal(FlagScheduleStatus.Applying, claimed.Status);
        Assert.Equal(newerToken, claimed.ClaimToken);

        // The newer owner releases with its own token: the claim is dropped.
        await newerOwner.ReleaseClaimedScheduleAsync(schedule.Id, newerToken.Value);
        await using var finalContext = new AppDbContext(CreateOptions());
        var released = await finalContext.Set<FlagSchedule>().SingleAsync(x => x.Id == schedule.Id);
        Assert.Equal(FlagScheduleStatus.PendingExecution, released.Status);
        Assert.Null(released.ClaimToken);
    }

    [DockerFact]
    public async Task CompletionWriteIsFencedByTheClaimToken()
    {
        var schedule = CreatePendingSchedule();
        await using (var seedContext = new AppDbContext(CreateOptions()))
        {
            await seedContext.Set<FlagSchedule>().AddAsync(schedule);
            await seedContext.SaveChangesAsync();
        }

        var owner = new FlagScheduleService(new AppDbContext(CreateOptions()));
        var token = await owner.TryClaimPendingScheduleAsync(schedule.Id);
        Assert.NotNull(token);

        // A completion with someone else's token matches nothing: the
        // schedule stays claimed by its owner.
        var stolen = await owner.CompleteClaimedScheduleAsync(schedule.Id, Guid.NewGuid(), schedule.CreatorId);
        Assert.False(stolen);
        await using (var verifyContext = new AppDbContext(CreateOptions()))
        {
            var stillClaimed = await verifyContext.Set<FlagSchedule>().SingleAsync(x => x.Id == schedule.Id);
            Assert.Equal(FlagScheduleStatus.Applying, stillClaimed.Status);
            Assert.Equal(token, stillClaimed.ClaimToken);
        }

        // The owner's own completion flips it to Applied and drops the token.
        var completed = await owner.CompleteClaimedScheduleAsync(schedule.Id, token.Value, schedule.CreatorId);
        Assert.True(completed);
        await using var appliedContext = new AppDbContext(CreateOptions());
        var applied = await appliedContext.Set<FlagSchedule>().SingleAsync(x => x.Id == schedule.Id);
        Assert.Equal(FlagScheduleStatus.Applied, applied.Status);
        Assert.Null(applied.ClaimToken);
    }

    [DockerFact]
    public async Task ACompletionReplayedAfterItsCommitStillReportsOwnership()
    {
        var schedule = CreatePendingSchedule();
        await using (var seedContext = new AppDbContext(CreateOptions()))
        {
            await seedContext.Set<FlagSchedule>().AddAsync(schedule);
            await seedContext.SaveChangesAsync();
        }

        var owner = new FlagScheduleService(new AppDbContext(CreateOptions()));
        var token = await owner.TryClaimPendingScheduleAsync(schedule.Id);
        Assert.NotNull(token);

        // The completion commits; with EnableRetryOnFailure a transient
        // failure after the commit makes EF replay the same statement, which
        // then updates zero rows. Applied is terminal, so the replay must
        // still report ownership — the worker reads the zero-row result as
        // "the schedule is already done", not "someone else owns it now".
        Assert.True(await owner.CompleteClaimedScheduleAsync(schedule.Id, token.Value, schedule.CreatorId));
        Assert.True(await owner.CompleteClaimedScheduleAsync(schedule.Id, token.Value, schedule.CreatorId));

        // A claim that was taken over reports no ownership: the schedule is
        // Applying under a newer token, not Applied.
        await owner.ReleaseClaimedScheduleAsync(schedule.Id, token.Value);
        var newerOwner = new FlagScheduleService(new AppDbContext(CreateOptions()));
        var newerToken = await newerOwner.TryClaimPendingScheduleAsync(schedule.Id);
        Assert.NotNull(newerToken);
        Assert.False(await owner.CompleteClaimedScheduleAsync(schedule.Id, token.Value, schedule.CreatorId));
    }
}
