namespace FastBip.DTOs.Order;

public class PublicOrderResponseDTO
{
    public string StoreName { get; set; } = string.Empty;

    /// <summary>Workspace behind the store, used for the Home Screen icon and logo.</summary>
    public Guid TenantId { get; set; }

    public string TenantName { get; set; } = string.Empty;

    /// <summary>Versioned public URL of the workspace logo; null when none is set.</summary>
    public string? TenantLogoUrl { get; set; }

    /// <summary>Owner website link; null when the workspace has none.</summary>
    public string? WebsiteUrl { get; set; }

    /// <summary>Owner Instagram link; null when the workspace has none.</summary>
    public string? InstagramUrl { get; set; }

    /// <summary>Unique internal id of this order, independent of the number.</summary>
    public Guid OrderId { get; set; }

    public string OrderNumber { get; set; } = string.Empty;

    public string Status { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; }

    public DateTime ExpiresAt { get; set; }

    /// <summary>
    /// Set only on the permanent-QR lookup. The page sends it back when it
    /// acknowledges the Ready status; it is not the full customer token.
    /// </summary>
    public string? OrderKey { get; set; }
}
