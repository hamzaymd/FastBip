using FastBip.DTOs.Store;

namespace FastBip.Services.Interfaces;

public interface IStoreService
{
    Task<StoreResponseDTO?> CreateForUserAsync(string userId, CreateStoreDTO dto);
    Task<List<StoreResponseDTO>> GetForUserAsync(string userId);

    Task<StoreResponseDTO?> GetPublicStoreAsync(Guid storeId);
    Task<StoreResponseDTO?> GetByIdAsync(Guid id, string userId, bool isAdmin);
    Task<bool> DeleteAsync(Guid id, string userId, bool isAdmin);

    // ── Employees ─────────────────────────────────────────────
    /// <summary>Null when the store does not exist or is outside the caller's tenant.</summary>
    Task<List<EmployeeResponseDTO>?> GetEmployeesAsync(Guid storeId, string requesterId, bool isAdmin);

    /// <summary>
    /// Adds a member of staff to the store. With <c>dto.CreateAccount</c> the API
    /// creates a brand new Employee account in the store's workspace and returns the
    /// credentials once; otherwise an existing account is linked. Throws when the plan
    /// limit, the workspace state or the data does not allow it.
    /// </summary>
    Task<EmployeeResponseDTO> AddEmployeeAsync(
        Guid storeId,
        AddStoreEmployeeDTO dto,
        string requesterId,
        bool isAdmin);

    Task<bool> RemoveEmployeeAsync(Guid storeId, string employeeUserId, string requesterId, bool isAdmin);
}