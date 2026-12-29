using Domain.RefreshTokens;
using MongoDB.Driver;

namespace Infrastructure.Services.MongoDb;

public class RefreshTokenService(MongoDbClient mongoDb) : MongoDbService<RefreshToken>(mongoDb), IRefreshTokenService
{
    public async Task RevokeAllAsync(Guid userId, string ipAddress)
    {
        var now = DateTime.UtcNow;
        var update = Builders<RefreshToken>.Update
            .Set(x => x.IsRevoked, true)
            .Set(x => x.RevokedAt, now)
            .Set(x => x.RevokedByIp, ipAddress)
            .Set(x => x.UpdatedAt, now);

        await Collection.UpdateManyAsync(x => x.UserId == userId && !x.IsRevoked && x.ExpiresAt > now, update);
    }
}