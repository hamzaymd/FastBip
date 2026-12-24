using FastBip.DTOs.Auth;
using Microsoft.AspNetCore.Identity;

namespace FastBip.Services.Interfaces
{
    public interface IAuthService
    {
        Task<AuthTokensDTO> LoginAsync(LoginDTO loginDTO);
        Task<IdentityResult> RegisterAsync(RegisterDTO registerDTO);
        Task<AuthTokensDTO?> RefreshAsync(string refreshToken);

        /// <summary>Emails a password reset link when the address has an account.</summary>
        Task RequestPasswordResetAsync(ForgotPasswordDTO dto);

        /// <summary>Sets a new password from the emailed link and ends old sessions.</summary>
        Task<IdentityResult> ResetPasswordAsync(ResetPasswordDTO dto);

        Task LogoutAsync(string token, string? refreshToken = null);
    }
}