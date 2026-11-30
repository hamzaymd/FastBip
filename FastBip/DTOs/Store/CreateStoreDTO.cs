using System.ComponentModel.DataAnnotations;

namespace FastBip.DTOs.Store
{
    public class CreateStoreDTO
    {
        [Required]
        [StringLength(200, MinimumLength = 1)]
        public string Name { get; set; } = string.Empty;
    }
}