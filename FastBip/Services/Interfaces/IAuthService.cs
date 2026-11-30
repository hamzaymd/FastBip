using FastBip.DTOs.Auth;
using Microsoft.AspNetCore.Identity;

namespace FastBip.Services.Interfaces
{
    public interface IAuthService
    {
        Task<AuthTokensDTO> LoginAsync(LoginDTO loginDTO);
        Task<IdentityResult> RegisterAsync(RegisterDTO registerDTO);
        Task<AuthTokensDTO?> RefreshAsync(string refreshToken);
        Task LogoutAsync(string token, string? refreshToken = null);
    }
}