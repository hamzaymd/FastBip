using System.ComponentModel.DataAnnotations;

namespace FastBip.DTOs.Users;

public class ChangePasswordDTO
{
    // Same maximum as RegisterDTO and LoginDTO: 100 characters.
    [StringLength(100)]
    public string CurrentPassword { get; set; } = string.Empty;

    [StringLength(100)]
    public string NewPassword { get; set; } = string.Empty;

    [StringLength(100)]
    public string ConfirmNewPassword { get; set; } = string.Empty;
}
