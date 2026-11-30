
namespace FastBip.DTOs.Users;

public class UserResponseDTO
{
    public string Id { get; set; } = string.Empty;

    public string FirstName { get; set; } = string.Empty;

    public string LastName { get; set; } = string.Empty;

    public string? Email { get; set; }

    public Guid? TenantId { get; set; }

    public List<string>? EmployeeIds { get; set; } = new();
}
