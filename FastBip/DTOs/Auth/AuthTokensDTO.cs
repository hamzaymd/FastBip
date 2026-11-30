namespace FastBip.DTOs.Auth;

/// <summary>
/// Issued by /api/Auth/login and /api/Auth/refresh.
/// </summary>
public class AuthTokensDTO
{
    public string Token { get; set; } = string.Empty;

    public string RefreshToken { get; set; } = string.Empty;
}
