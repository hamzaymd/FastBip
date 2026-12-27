using System.Security.Cryptography;
using System.Text;
using FastBip.Data;
using FastBip.Models;
using FastBip.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace FastBip.Services;

/// <summary>
/// Issues opaque refresh tokens. Only their SHA-256 hash is stored, so a database
/// leak cannot be replayed. Tokens are rotated on every refresh.
/// </summary>
public class RefreshTokenService : IRefreshTokenService
{
    private const int TokenSizeBytes = 32;
    private const int DefaultLifetimeDays = 14;

    private readonly ApplicationDbContext _context;
    private readonly IConfiguration _configuration;

    public RefreshTokenService(
        ApplicationDbContext context,
        IConfiguration configuration)
    {
        _context = context;
        _configuration = configuration;
    }

    public async Task<string> GenerateRefreshTokenAsync(AppUser user)
    {
        var token = RandomNumberGenerator.GetBytes(TokenSizeBytes);

        var value = Convert.ToBase64String(token)
            .Replace("+", "-")
            .Replace("/", "_")
            .TrimEnd('=');

        var lifetimeDays = Math.Max(
            1,
            _configuration.GetValue("Jwt:RefreshTokenDays", DefaultLifetimeDays));

        var now = DateTime.UtcNow;

        _context.RefreshTokens.Add(new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            TokenHash = HashToken(value),
            CreatedAt = now,
            ExpiresAt = now.AddDays(lifetimeDays)
        });

        await _context.SaveChangesAsync();

        return value;
    }

    public async Task<AppUser?> GetUserAsync(string refreshToken)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
            return null;

        var hash = HashToken(refreshToken);

        var record = await _context.RefreshTokens
            .AsNoTracking()
            .Include(token => token.User)
            .FirstOrDefaultAsync(token => token.TokenHash == hash);

        return record?.User;
    }

    public async Task<bool> ValidateRefreshTokenAsync(
        string refreshToken,
        AppUser user)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
            return false;

        var hash = HashToken(refreshToken);
        var now = DateTime.UtcNow;

        return await _context.RefreshTokens
            .AsNoTracking()
            .AnyAsync(token =>
                token.TokenHash == hash
                && token.UserId == user.Id
                && token.RevokedAt == null
                && token.ExpiresAt > now);
    }

    public async Task RevokeRefreshTokenAsync(string refreshToken)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
            return;

        var hash = HashToken(refreshToken);

        var record = await _context.RefreshTokens
            .FirstOrDefaultAsync(token => token.TokenHash == hash
                && token.RevokedAt == null);

        if (record is null)
            return;

        record.RevokedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync();
    }

    public async Task<bool> TryConsumeRefreshTokenAsync(
        string refreshToken,
        string userId)
    {
        if (string.IsNullOrWhiteSpace(refreshToken) || string.IsNullOrWhiteSpace(userId))
            return false;

        var hash = HashToken(refreshToken);
        var now = DateTime.UtcNow;

        // One UPDATE decides the race: only the request that flips RevokedAt from
        // NULL wins, the others see zero affected rows.
        var updated = await _context.RefreshTokens
            .Where(token =>
                token.TokenHash == hash
                && token.UserId == userId
                && token.RevokedAt == null
                && token.ExpiresAt > now)
            .ExecuteUpdateAsync(setters =>
                setters.SetProperty(token => token.RevokedAt, now));

        return updated == 1;
    }

    public async Task RevokeAllRefreshTokensAsync(string userId)
    {
        var now = DateTime.UtcNow;

        await _context.RefreshTokens
            .Where(token => token.UserId == userId
                && token.RevokedAt == null
                && token.ExpiresAt > now)
            .ExecuteUpdateAsync(setters =>
                setters.SetProperty(token => token.RevokedAt, now));
    }

    private static string HashToken(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
