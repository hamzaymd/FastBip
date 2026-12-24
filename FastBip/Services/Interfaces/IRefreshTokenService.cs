using FastBip.Models;

namespace FastBip.Services.Interfaces;

public interface IRefreshTokenService
{
    Task<string> GenerateRefreshTokenAsync(AppUser user);

    Task<AppUser?> GetUserAsync(string refreshToken);

    Task<bool> ValidateRefreshTokenAsync(
        string refreshToken,
        AppUser user);

    Task RevokeRefreshTokenAsync(string refreshToken);

    Task RevokeAllRefreshTokensAsync(string userId);
}