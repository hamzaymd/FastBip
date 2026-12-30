namespace FastBip.Services;

/// <summary>Builds the public, versioned URL of a workspace logo.</summary>
public static class TenantBrandingUrls
{
    public static string? Logo(Guid tenantId, bool hasLogo, DateTime? updatedAt) =>
        hasLogo
            ? $"/api/public/tenants/{tenantId}/logo?v={updatedAt?.Ticks ?? 0}"
            : null;
}
