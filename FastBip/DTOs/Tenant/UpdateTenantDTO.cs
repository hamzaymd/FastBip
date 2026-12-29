using System.ComponentModel.DataAnnotations;

namespace FastBip.DTOs.Tenant
{
    public class UpdateTenantDTO
    {
        [Required]
        [StringLength(200, MinimumLength = 1)]
        public string Name { get; set; } = string.Empty;

        /// <summary>Optional new plan: "Trial", "Starter" or "Pro".</summary>
        public string? Plan { get; set; }
    }
}