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

    // ── Self-service flow (client creates their own) ──────────
    Task<TenantResponseDTO?> AddTenantForUserAsync(string userId, AddTenantDTO dto);

    Task<TenantResponseDTO?> UpdateTenantAsync(Guid id, UpdateTenantDTO dto);
    Task<bool> DeleteTenantAsync(Guid id);
}