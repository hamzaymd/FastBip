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

    /// <summary>
    /// Atomically marks one live refresh token as used. Returns false when the
    /// token was already revoked or expired, so two concurrent refreshes cannot
    /// both rotate the same token.
    /// </summary>
    Task<bool> TryConsumeRefreshTokenAsync(string refreshToken, string userId);

    Task RevokeAllRefreshTokensAsync(string userId);
}