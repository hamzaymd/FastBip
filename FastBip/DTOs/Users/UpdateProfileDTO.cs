
namespace FastBip.DTOs.Users;

public class UpdateProfileDTO
{
    public string FirstName { get; set; } = string.Empty;

    public string LastName { get; set; } = string.Empty;

    public string? Email { get; set; }
}
