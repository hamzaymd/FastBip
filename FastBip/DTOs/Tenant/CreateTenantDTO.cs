using System.ComponentModel.DataAnnotations;

namespace FastBip.DTOs.Tenant
{
    public class CreateTenantDTO
    {
        [Required]
        [StringLength(200, MinimumLength = 1)]
        public string Name { get; set; } = string.Empty;
    }
}