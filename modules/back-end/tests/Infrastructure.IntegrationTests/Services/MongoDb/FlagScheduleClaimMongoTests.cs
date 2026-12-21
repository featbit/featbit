using Domain.FlagSchedules;
using Infrastructure.IntegrationTests.Fixtures;
using Infrastructure.Persistence.MongoDb;
using Infrastructure.Services.MongoDb;
using Microsoft.Extensions.Options;

namespace Infrastructure.IntegrationTests.Services.MongoDb;

/// <summary>
/// #1160 acceptance, MongoDB side: the schedule claim is owned through a token
/// stamped by the same conditional update that flips PendingExecution to
/// Applying. Two racing callers yield exactly one winner, and a stale owner's
/// release with a taken-over claim token leaves the newer worker's claim intact.
///
/// Integration test against the shared MongoDB Testcontainers fixture, in a
/// unique throwaway database that is dropped on dispose.
/// </summary>
[Collection(MongoCollection.Name)]
public sealed class FlagScheduleClaimMongoTests : IntegrationTestBase, IAsyncLifetime
{
    private readonly MongoDbFixture _fixture;

    public FlagScheduleClaimMongoTests(MongoDbFixture fixture)
    {
        _fixture = fixture;
    }

    private readonly string _dbName = $"featbit_schedule_claim_{Guid.NewGuid():N}";
    private MongoDbClient _mongoDb = null!;

    public async ValueTask InitializeAsync()
    {
        if (!DockerAvailability.IsAvailable)
        {
            return;
        }

        var options = Options.Create(new MongoDbOptions
        {
            ConnectionString = _fixture.ConnectionString,
            Database = _dbName
        });

        _mongoDb = new MongoDbClient(options);

        await _mongoDb.Database.RunCommandAsync<MongoDB.Bson.BsonDocument>(
            new MongoDB.Bson.BsonDocument("ping", 1));
    }

    public async ValueTask DisposeAsync()
    {
        if (_mongoDb != null!)
        {
            await _mongoDb.Database.Client.DropDatabaseAsync(_dbName);
        }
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
        var service = new FlagScheduleService(_mongoDb);
        await service.AddOneAsync(schedule);

        // Two independent service instances poll the same due schedule.
        var serviceA = new FlagScheduleService(_mongoDb);
        var serviceB = new FlagScheduleService(_mongoDb);

        var tokens = await Task.WhenAll(
            serviceA.TryClaimPendingScheduleAsync(schedule.Id),
            serviceB.TryClaimPendingScheduleAsync(schedule.Id));

        Assert.Single(tokens.Where(token => token is not null));
    }

    [DockerFact]
    public async Task StaleOwnerCannotReleaseNewerWorkersClaim()
    {
        var schedule = CreatePendingSchedule();
        var service = new FlagScheduleService(_mongoDb);
        await service.AddOneAsync(schedule);

        var staleOwner = new FlagScheduleService(_mongoDb);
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
        var newerOwner = new FlagScheduleService(_mongoDb);
        var newerToken = await newerOwner.TryClaimPendingScheduleAsync(schedule.Id);
        Assert.NotNull(newerToken);
        Assert.NotEqual(staleToken, newerToken);

        // The stale owner tries to release with its expired token: the newer
        // worker's claim must survive.
        await staleOwner.ReleaseClaimedScheduleAsync(schedule.Id, staleToken.Value);
        var claimed = await service.GetAsync(schedule.Id);
        Assert.Equal(FlagScheduleStatus.Applying, claimed.Status);
        Assert.Equal(newerToken, claimed.ClaimToken);

        // The newer owner releases with its own token: the claim is dropped.
        await newerOwner.ReleaseClaimedScheduleAsync(schedule.Id, newerToken.Value);
        var released = await service.GetAsync(schedule.Id);
        Assert.Equal(FlagScheduleStatus.PendingExecution, released.Status);
        Assert.Null(released.ClaimToken);
    }

    [DockerFact]
    public async Task CompletionWriteIsFencedByTheClaimToken()
    {
        var schedule = CreatePendingSchedule();
        var service = new FlagScheduleService(_mongoDb);
        await service.AddOneAsync(schedule);

        var owner = new FlagScheduleService(_mongoDb);
        var token = await owner.TryClaimPendingScheduleAsync(schedule.Id);
        Assert.NotNull(token);

        // A completion with someone else's token matches nothing: the
        // schedule stays claimed by its owner.
        var stolen = await owner.CompleteClaimedScheduleAsync(schedule.Id, Guid.NewGuid(), schedule.CreatorId);
        Assert.False(stolen);
        var stillClaimed = await service.GetAsync(schedule.Id);
        Assert.Equal(FlagScheduleStatus.Applying, stillClaimed.Status);
        Assert.Equal(token, stillClaimed.ClaimToken);

        // The owner's own completion flips it to Applied and drops the token.
        var completed = await owner.CompleteClaimedScheduleAsync(schedule.Id, token.Value, schedule.CreatorId);
        Assert.True(completed);
        var applied = await service.GetAsync(schedule.Id);
        Assert.Equal(FlagScheduleStatus.Applied, applied.Status);
        Assert.Null(applied.ClaimToken);
    }
}
