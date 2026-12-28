using Domain.RefreshTokens;

namespace Application.Services;

public interface IRefreshTokenService : IService<RefreshToken>
{
    Task RevokeAllAsync(Guid userId, string ipAddress);
}