using System.ComponentModel.DataAnnotations;

namespace FastBip.DTOs.Users
{
    public class ChangeUserRoleDTO
    {
        [Required]
        [StringLength(50, MinimumLength = 1)]
        public string Role { get; set; } = string.Empty;
    }
}