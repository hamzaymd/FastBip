
using FastBip.Models;
using FastBip.Services.Interfaces;
using Microsoft.AspNetCore.Identity;
using Microsoft.IdentityModel.Tokens;
using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;

namespace FastBip.Services;

public class JWTService : IJWTService
{
    /// <summary>Per-user token version, checked against the database on every request.</summary>
    public const string AccessTokenVersionClaim = "token_version";

    private readonly IConfiguration _configuration;
    private readonly UserManager<AppUser> _userManager;

    public JWTService(
        IConfiguration configuration,
        UserManager<AppUser> userManager)
    {
        _configuration = configuration;
        _userManager = userManager;
    }

    public async Task<string> GenerateTokenAsync(AppUser user)
    {
        // 1. Read JWT configuration
        var secretKey = _configuration["Jwt:SecretKey"]
            ?? throw new InvalidOperationException("JWT secret is missing.");

        var issuer = _configuration["Jwt:Issuer"]
            ?? throw new InvalidOperationException("JWT issuer is missing.");

        var audience = _configuration["Jwt:Audience"]
            ?? throw new InvalidOperationException("JWT audience is missing.");

        var expirationMinutes = _configuration.GetValue<int>(
            "Jwt:ExpirationInMinutes");

        if (expirationMinutes <= 0)
            throw new InvalidOperationException("Invalid JWT expiration.");

        var keyBytes = Encoding.UTF8.GetBytes(secretKey);

        if (keyBytes.Length < 32)
            throw new InvalidOperationException(
                "JWT secret must be at least 32 bytes.");

        // 2. Retrieve user roles
        var roles = await _userManager.GetRolesAsync(user);

        // 3. Create claims
        var claims = new List<Claim>
        {
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new Claim(
                AccessTokenVersionClaim,
                user.AccessTokenVersion.ToString(CultureInfo.InvariantCulture)),
            new Claim(ClaimTypes.NameIdentifier, user.Id),
            new Claim(ClaimTypes.Name, user.UserName ?? string.Empty),
            new Claim(ClaimTypes.Email, user.Email ?? string.Empty)
        };

        foreach (var role in roles)
        {
            claims.Add(new Claim(ClaimTypes.Role, role));
        }

        // 4. Create signing key
        var securityKey = new SymmetricSecurityKey(keyBytes);

        // 5. Create signing credentials
        var credentials = new SigningCredentials(
            securityKey,
            SecurityAlgorithms.HmacSha256
        );

        // 6. Create JWT
        var expiration = DateTime.UtcNow.AddMinutes(expirationMinutes);

        var token = new JwtSecurityToken(
            issuer: issuer,
            audience: audience,
            claims: claims,
            notBefore: DateTime.UtcNow,
            expires: expiration,
            signingCredentials: credentials
        );
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
