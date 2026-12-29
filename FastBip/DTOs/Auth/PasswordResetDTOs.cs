using System.ComponentModel.DataAnnotations;

namespace FastBip.DTOs.Auth;

public class ForgotPasswordDTO
{
    [Required(ErrorMessage = "Email is required.")]
    [EmailAddress(ErrorMessage = "Enter a valid email address.")]
    [StringLength(256)]
    public string Email { get; set; } = string.Empty;

    /// <summary>Language for the email text: en, fr or ar.</summary>
    [StringLength(8)]
    public string? Language { get; set; }
}

public class ResetPasswordDTO
{
    [Required(ErrorMessage = "Email is required.")]
    [EmailAddress(ErrorMessage = "Enter a valid email address.")]
    [StringLength(256)]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Reset link token is required.")]
    [StringLength(4096)]
    public string Token { get; set; } = string.Empty;

    [Required(ErrorMessage = "New password is required.")]
    // Same maximum as register, login and change password: 100 characters.
    [StringLength(100)]
    public string NewPassword { get; set; } = string.Empty;
}
