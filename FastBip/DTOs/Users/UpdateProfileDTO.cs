using System.ComponentModel.DataAnnotations;

namespace FastBip.DTOs.Users;

public class UpdateProfileDTO
{
    [StringLength(100)]
    public string FirstName { get; set; } = string.Empty;

    [StringLength(100)]
    public string LastName { get; set; } = string.Empty;

    [StringLength(256)]
    public string? Email { get; set; }
}
