using FastBip.DTOs.Users;
using Microsoft.AspNetCore.Identity;

namespace FastBip.Services.Interfaces;

public interface IUserService
{
    // User retrieval
    Task<UserResponseDTO?> GetUserByIdAsync(string id);
    Task<List<UserResponseDTO>> GetListUsersAsync();

    // User management
    Task<(UserResponseDTO? User, IdentityResult? Error)> CreateUserAsync(CreateUserDTO dto);
    Task<UserResponseDTO?> UpdateProfileAsync(string userId, UpdateProfileDTO dto);

    Task<bool> DeactivateUserAsync(string id);
    Task<bool> ReactivateUserAsync(string id);
    Task<bool> DeleteUserAsync(string id);

    // Password management
    Task<bool> ChangePasswordAsync(string userId, ChangePasswordDTO dto);

    Task<bool> ChangeUserRoleAsync(string userId, string newRole);

    Task<string?> GetUserRole(string userId);
}