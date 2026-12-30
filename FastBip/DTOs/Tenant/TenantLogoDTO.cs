using System.ComponentModel.DataAnnotations;

namespace FastBip.DTOs.Tenant;

/// <summary>Browser-resized square PNG sent as a data URL or plain base64.</summary>
public class TenantLogoDTO
{
    [Required]
    public string ImageBase64 { get; set; } = string.Empty;
}
