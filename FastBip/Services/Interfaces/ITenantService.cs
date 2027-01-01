using FastBip.DTOs.Store;
using FastBip.DTOs.Tenant;

namespace FastBip.Services.Interfaces;

public interface ITenantService
{
    Task<TenantResponseDTO?> GetTenantByIdAsync(Guid id);
    Task<TenantResponseDTO?> GetTenantByUserIdAsync(string userId);
    Task<List<TenantResponseDTO>> GetAllTenantsAsync();

    // ── Admin flow ────────────────────────────────────────────
    Task<TenantResponseDTO> CreateTenantAsync(CreateTenantDTO dto);
    Task<bool> AssignUserToTenantAsync(Guid tenantId, string userId);
    Task<bool> RemoveUserFromTenantAsync(Guid tenantId, string userId);

    /// <summary>Stores of one workspace; null when the tenant does not exist.</summary>
    Task<List<StoreResponseDTO>?> GetStoresAsync(Guid tenantId);

    // ── Self-service flow (client creates their own) ──────────
    Task<TenantResponseDTO?> AddTenantForUserAsync(string userId, AddTenantDTO dto);

    Task<TenantResponseDTO?> UpdateTenantAsync(Guid id, UpdateTenantDTO dto);
    Task<bool> DeleteTenantAsync(Guid id);

    // ── Branding (logo) ───────────────────────────────────────
    Task<TenantBrandingDTO?> GetBrandingAsync(Guid tenantId);
    Task<TenantBrandingDTO?> GetBrandingForUserAsync(string userId);
    Task<StoreBrandingDTO?> GetStoreBrandingAsync(Guid storeId);
    Task<byte[]?> GetLogoAsync(Guid tenantId);
    Task<TenantResponseDTO?> SetLogoAsync(Guid tenantId, string imageBase64);
    Task<TenantResponseDTO?> RemoveLogoAsync(Guid tenantId);

    /// <summary>Replaces the website and Instagram links; an empty value removes a link.</summary>
    Task<TenantResponseDTO?> SetSocialLinksAsync(Guid tenantId, TenantSocialLinksDTO dto);
}