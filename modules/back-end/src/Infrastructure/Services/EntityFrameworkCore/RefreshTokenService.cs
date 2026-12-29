using Domain.RefreshTokens;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Services.EntityFrameworkCore;

public class RefreshTokenService(AppDbContext dbContext)
    : EntityFrameworkCoreService<RefreshToken>(dbContext), IRefreshTokenService
{
    public async Task RevokeAllAsync(Guid userId, string ipAddress)
    {
        var now = DateTime.UtcNow;
        await Queryable
            .Where(x => x.UserId == userId && !x.IsRevoked && x.ExpiresAt > now)
            .ExecuteUpdateAsync(update => update
                .SetProperty(x => x.IsRevoked, true)
                .SetProperty(x => x.RevokedAt, now)
                .SetProperty(x => x.RevokedByIp, ipAddress)
                .SetProperty(x => x.UpdatedAt, now));
    }
}