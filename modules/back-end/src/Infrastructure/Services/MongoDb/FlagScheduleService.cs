using Domain.FlagChangeRequests;
using Domain.FlagSchedules;
using MongoDB.Driver;

namespace Infrastructure.Services.MongoDb;

public class FlagScheduleService(MongoDbClient mongoDb) : MongoDbService<FlagSchedule>(mongoDb), IFlagScheduleService
{
    public async Task DeleteAsync(Guid id)
    {
        await Collection.DeleteOneAsync(x => x.Id == id);

        // delete related flag change requests
        await MongoDb.CollectionOf<FlagChangeRequest>().DeleteOneAsync(x => x.ScheduleId == id);
    }

    public async Task<Guid?> TryClaimPendingScheduleAsync(Guid id, CancellationToken cancellationToken = default)
    {
        // One conditional UPDATE: the instance whose update matches the row
        // flips it from PendingExecution to Applying and owns the schedule;
        // every other instance matches zero documents. The claim token is
        // stamped by the same update, so ownership is never separable from
        // the status flip.
        var claimToken = Guid.NewGuid();

        var filter = Builders<FlagSchedule>.Filter.And(
            Builders<FlagSchedule>.Filter.Eq(x => x.Id, id),
            Builders<FlagSchedule>.Filter.Eq(x => x.Status, FlagScheduleStatus.PendingExecution));
        var update = Builders<FlagSchedule>.Update
            .Set(x => x.Status, FlagScheduleStatus.Applying)
            .Set(x => x.ClaimToken, claimToken)
            .Set(x => x.UpdatedAt, DateTime.UtcNow);

        var result = await Collection.UpdateOneAsync(filter, update, cancellationToken: cancellationToken);

        return result.ModifiedCount == 1 ? claimToken : null;
    }

    public async Task ReleaseClaimedScheduleAsync(Guid id, Guid claimToken, CancellationToken cancellationToken = default)
    {
        // Only the claim the releasing worker acquired is dropped; a stale
        // owner whose claim was taken over cannot undo the newer worker's
        // claim.
        var filter = Builders<FlagSchedule>.Filter.And(
            Builders<FlagSchedule>.Filter.Eq(x => x.Id, id),
            Builders<FlagSchedule>.Filter.Eq(x => x.Status, FlagScheduleStatus.Applying),
            Builders<FlagSchedule>.Filter.Eq(x => x.ClaimToken, claimToken));
        var update = Builders<FlagSchedule>.Update
            .Set(x => x.Status, FlagScheduleStatus.PendingExecution)
            .Set(x => x.ClaimToken, (Guid?)null)
            .Set(x => x.UpdatedAt, DateTime.UtcNow);

        await Collection.UpdateOneAsync(filter, update, cancellationToken: cancellationToken);
    }

    public async Task ReleaseStaleClaimsAsync(TimeSpan staleAfter, CancellationToken cancellationToken = default)
    {
        // A claim whose apply has not finished within staleAfter was abandoned
        // (the applying instance crashed mid-apply): hand the schedule back.
        var staleBefore = DateTime.UtcNow - staleAfter;
        var filter = Builders<FlagSchedule>.Filter.And(
            Builders<FlagSchedule>.Filter.Eq(x => x.Status, FlagScheduleStatus.Applying),
            Builders<FlagSchedule>.Filter.Lt(x => x.UpdatedAt, staleBefore));
        var update = Builders<FlagSchedule>.Update
            .Set(x => x.Status, FlagScheduleStatus.PendingExecution)
            .Set(x => x.UpdatedAt, DateTime.UtcNow);

        await Collection.UpdateManyAsync(filter, update, cancellationToken: cancellationToken);
    }

    public async Task<bool> CompleteClaimedScheduleAsync(Guid id, Guid claimToken, Guid updatorId, CancellationToken cancellationToken = default)
    {
        // The success write is fenced like the release: it only lands while
        // this caller still owns the claim, so a stale owner cannot overwrite
        // the newer owner's Applying state (and clear its token) mid-apply.
        var filter = Builders<FlagSchedule>.Filter.And(
            Builders<FlagSchedule>.Filter.Eq(x => x.Id, id),
            Builders<FlagSchedule>.Filter.Eq(x => x.Status, FlagScheduleStatus.Applying),
            Builders<FlagSchedule>.Filter.Eq(x => x.ClaimToken, claimToken));
        var update = Builders<FlagSchedule>.Update
            .Set(x => x.Status, FlagScheduleStatus.Applied)
            .Set(x => x.ClaimToken, (Guid?)null)
            .Set(x => x.UpdatorId, updatorId)
            .Set(x => x.UpdatedAt, DateTime.UtcNow);

        var result = await Collection.UpdateOneAsync(filter, update, cancellationToken: cancellationToken);

        if (result.ModifiedCount == 1)
        {
            return true;
        }

        // A zero-modified result is not always lost ownership. A retryable
        // write whose acknowledgement was lost is retried by the driver and
        // then matches zero documents. Applied is terminal and only a fenced
        // completion writes it, so an already Applied schedule says this
        // completion landed.
        return await Collection
            .Find(Builders<FlagSchedule>.Filter.And(
                Builders<FlagSchedule>.Filter.Eq(x => x.Id, id),
                Builders<FlagSchedule>.Filter.Eq(x => x.Status, FlagScheduleStatus.Applied)))
            .AnyAsync(cancellationToken);
    }
}