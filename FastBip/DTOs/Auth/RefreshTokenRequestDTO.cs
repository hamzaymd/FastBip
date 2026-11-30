using System.ComponentModel.DataAnnotations;

namespace FastBip.DTOs.Auth;

public class RefreshTokenRequestDTO
{
    [Required(ErrorMessage = "Refresh token is required.")]
    public string RefreshToken { get; set; } = string.Empty;
}
