using FastBip.Data;
using FastBip.Errors;
using FastBip.Models;
using FastBip.Services.Interfaces;
using FastBip.DTOs.Users;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace FastBip.Services
{
    public class UserService : IUserService
    {
        private readonly UserManager<AppUser> _userManager;
        private readonly RoleManager<IdentityRole> _roleManager;   // ← fixed generic
        private readonly ApplicationDbContext _context;
        private readonly IRefreshTokenService _refreshTokens;

        public UserService(
            UserManager<AppUser> userManager,
            RoleManager<IdentityRole> roleManager,
            ApplicationDbContext context,
            IRefreshTokenService refreshTokens)
        {
            _userManager = userManager;
            _roleManager = roleManager;
            _context = context;
            _refreshTokens = refreshTokens;
        }

        public async Task<List<UserResponseDTO>> GetListUsersAsync()
        {
            var users = await _userManager.Users
                .Select(user => new UserResponseDTO
                {
                    Id = user.Id,
                    FirstName = user.FirstName,
                    LastName = user.LastName,
                    Email = user.Email,
                    TenantId = user.TenantId
                })
                .ToListAsync();

            var links = await _context.RestaurantEmployees
                .AsNoTracking()
                .Select(e => new { e.UserId, e.RestaurantId })
                .ToListAsync();

            var storesByUser = links
                .GroupBy(l => l.UserId)
                .ToDictionary(
                    g => g.Key,
                    g => g.Select(l => l.RestaurantId.ToString()).ToList());

            foreach (var user in users)
            {
                user.EmployeeIds = storesByUser.TryGetValue(user.Id, out var storeIds)
                    ? storeIds
                    : new List<string>();
            }

            return users;
        }

        public async Task<UserResponseDTO?> GetUserByIdAsync(string id)   // ← nullable
        {
            var user = await _userManager.FindByIdAsync(id);
            if (user is null) return null;

            var employeeStoreIds = (await _context.RestaurantEmployees
                .AsNoTracking()
                .Where(e => e.UserId == user.Id)
                .Select(e => e.RestaurantId)
                .ToListAsync())
                .Select(id => id.ToString())
                .ToList();

            return new UserResponseDTO
            {
                Id = user.Id,
                FirstName = user.FirstName,
                LastName = user.LastName,
                Email = user.Email,
                TenantId = user.TenantId,
                EmployeeIds = employeeStoreIds
            };
        }

        public async Task<(UserResponseDTO? User, IdentityResult? Error)> CreateUserAsync(CreateUserDTO dto)
        {
            if (!await _roleManager.RoleExistsAsync(dto.Role))
                return (null, null);

            if (dto.TenantId.HasValue && !await _context.Tenants.AnyAsync(t => t.Id == dto.TenantId))
                return (null, null);

            var user = new AppUser
            {
                UserName = dto.Username.Trim(),
                Email = dto.Email.Trim(),
                FirstName = dto.FirstName.Trim(),
                LastName = dto.LastName.Trim(),
                TenantId = dto.TenantId
            };

            var created = await _userManager.CreateAsync(user, dto.Password);
            if (!created.Succeeded) return (null, created);

            var role = await _userManager.AddToRoleAsync(user, dto.Role);
            if (!role.Succeeded)
            {
                // Do not leave an account behind with no role.
                await _userManager.DeleteAsync(user);
                return (null, role);
            }

            return (await GetUserByIdAsync(user.Id), null);
        }

        public async Task<UserResponseDTO?> UpdateProfileAsync(string userId, UpdateProfileDTO info)
        {
            var user = await _userManager.FindByIdAsync(userId);
            if (user is null) return null;

            user.FirstName = info.FirstName;
            user.LastName = info.LastName;

            if (!string.IsNullOrWhiteSpace(info.Email) &&
                !string.Equals(user.Email, info.Email, StringComparison.OrdinalIgnoreCase))
            {
                var token = await _userManager.GenerateChangeEmailTokenAsync(user, info.Email);
                var result = await _userManager.ChangeEmailAsync(user, info.Email, token);
                if (!result.Succeeded) return null;
            }
            else
            {
                var result = await _userManager.UpdateAsync(user);
                if (!result.Succeeded) return null;
            }

            return new UserResponseDTO
            {
                Id = user.Id,
                FirstName = user.FirstName,
                LastName = user.LastName,
                Email = user.Email,
                TenantId = user.TenantId
            };
        }

        public async Task<bool> DeactivateUserAsync(string id)
        {
            var user = await _userManager.FindByIdAsync(id);
            if (user is null) return false;

            await EnsureNotLastActiveAdminAsync(user);

            if (!user.IsDeactivated)
            {
                user.IsDeactivated = true;

                var result = await _userManager.UpdateAsync(user);
                if (!result.Succeeded) return false;
            }

            // End every session, including one opened before this deploy.
            await EndAllSessionsAsync(user.Id);
            return true;
        }

        public async Task<bool> ReactivateUserAsync(string id)
        {
            var user = await _userManager.FindByIdAsync(id);
            if (user is null) return false;

            if (user.IsDeactivated)
            {
                user.IsDeactivated = false;

                var result = await _userManager.UpdateAsync(user);
                if (!result.Succeeded) return false;
            }

            return true;
        }

        public async Task<bool> DeleteUserAsync(string id)
        {
            var user = await _userManager.FindByIdAsync(id);
            if (user is null) return false;

            await EnsureNotLastActiveAdminAsync(user);

            var result = await _userManager.DeleteAsync(user);
            return result.Succeeded;
        }

        public async Task<bool> ChangePasswordAsync(string userId, ChangePasswordDTO dto)
        {
            var user = await _userManager.FindByIdAsync(userId);
            if (user is null) return false;

            if (dto.NewPassword != dto.ConfirmNewPassword) return false;

            var result = await _userManager.ChangePasswordAsync(
                user, dto.CurrentPassword, dto.NewPassword);

            if (!result.Succeeded) return false;

            // The password changed: end every access and refresh token from
            // before the change, on this device and on all others.
            await EndAllSessionsAsync(user.Id);
            return true;
        }

        /// <summary>
        /// Revokes all refresh tokens and bumps the access-token version, so
        /// tokens issued earlier are rejected on their next request.
        /// </summary>
        private async Task EndAllSessionsAsync(string userId)
        {
            await _refreshTokens.RevokeAllRefreshTokensAsync(userId);

            await _context.Users
                .Where(candidate => candidate.Id == userId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(
                    candidate => candidate.AccessTokenVersion,
                    candidate => candidate.AccessTokenVersion + 1));
        }

        public async Task<bool> ChangeUserRoleAsync(string userId, string newRole)
        {
            var user = await _userManager.FindByIdAsync(userId);
            if (user is null) return false;

            if (!await _roleManager.RoleExistsAsync(newRole)) return false;

            var currentRoles = await _userManager.GetRolesAsync(user);

            if (currentRoles.Count == 1 && currentRoles[0] == newRole)
                return true;

            // Removing the Admin role from the last active administrator would
            // leave the platform without anyone who can manage it.
            if (currentRoles.Contains("Admin")
                && !string.Equals(newRole, "Admin", StringComparison.OrdinalIgnoreCase))
            {
                await EnsureNotLastActiveAdminAsync(user);
            }

            var toRemove = currentRoles.Where(r => r != newRole).ToList();
            if (toRemove.Count > 0)
            {
                var removeResult = await _userManager.RemoveFromRolesAsync(user, toRemove);
                if (!removeResult.Succeeded) return false;
            }

            if (!currentRoles.Contains(newRole))
            {
                var addResult = await _userManager.AddToRoleAsync(user, newRole);
                if (!addResult.Succeeded) return false;
            }

            // The role claim lives in the access token. Bump the per-user version so
            // a demoted (or promoted) user cannot keep the old role for 15 minutes;
            // the browser refreshes its token on the next 401 and gets the new claim.
            await _context.Users
                .Where(candidate => candidate.Id == userId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(
                    candidate => candidate.AccessTokenVersion,
                    candidate => candidate.AccessTokenVersion + 1));

            return true;
        }

        /// <summary>
        /// Throws when <paramref name="user"/> is the only active platform
        /// administrator, so deactivating, deleting or demoting that account is
        /// refused with a clear 400 instead of locking everyone out.
        /// </summary>
        private async Task EnsureNotLastActiveAdminAsync(AppUser user)
        {
            if (!await _userManager.IsInRoleAsync(user, "Admin"))
                return;

            var admins = await _userManager.GetUsersInRoleAsync("Admin");

            if (!admins.Any(other => other.Id != user.Id && !other.IsDeactivated))
            {
                throw new BadRequestException(
                    "At least one active administrator is required.");
            }
        }

        public async Task<string?> GetUserRole(string userId)
        {
            var user = await _userManager.FindByIdAsync(userId);
            if (user is null) return null;

            var roles = await _userManager.GetRolesAsync(user);
            return roles.FirstOrDefault();
        }
    }
}