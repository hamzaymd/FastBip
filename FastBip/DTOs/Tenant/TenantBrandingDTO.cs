namespace FastBip.DTOs.Tenant;

/// <summary>Public branding of a workspace: used for icons, manifests and alerts.</summary>
public class TenantBrandingDTO
{
    public Guid TenantId { get; set; }

    public string TenantName { get; set; } = string.Empty;

    /// <summary>Versioned public URL of the logo; null when the tenant has no logo.</summary>
    public string? LogoUrl { get; set; }
}

/// <summary>Branding behind a store's permanent QR page.</summary>
public class StoreBrandingDTO : TenantBrandingDTO
{
    public string StoreName { get; set; } = string.Empty;
}
