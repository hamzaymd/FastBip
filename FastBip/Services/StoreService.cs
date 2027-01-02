using FastBip.Data;
using FastBip.DTOs.Store;
using FastBip.Errors;
using FastBip.Models;
using FastBip.Services.Interfaces;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;

namespace FastBip.Services
{
    public class StoreService : IStoreService
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<AppUser> _userManager;

        public StoreService(ApplicationDbContext context, UserManager<AppUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        public async Task<StoreResponseDTO?> CreateForUserAsync(string userId, CreateStoreDTO dto)
        {
            var user = await _userManager.FindByIdAsync(userId);
            if (user is null || !user.TenantId.HasValue)
                return null;   // user has no tenant → can't create stores

            var tenant = await GetWritableTenantAsync(user.TenantId.Value);

            var storeLimit = TenantLimits.For(tenant.Plan).Stores;
            var storesUsed = await _context.Stores.CountAsync(s => s.TenantId == tenant.Id);

            if (storesUsed >= storeLimit)
            {
                throw new BadRequestException(
                    $"The {tenant.Plan} plan allows {storeLimit} store(s). Upgrade the plan to add more.");
            }

            var store = new Store
            {
                Id = Guid.NewGuid(),
                Name = dto.Name.Trim(),
                TenantId = user.TenantId.Value
            };

            _context.Stores.Add(store);

            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                throw new BadRequestException(
                    "A store with that name already exists in your workspace.");
            }

            return new StoreResponseDTO
            {
                Id = store.Id,
                Name = store.Name,
                TenantId = store.TenantId
            };
        }

        public async Task<List<StoreResponseDTO>> GetForUserAsync(string userId)
        {
            var user = await _userManager.FindByIdAsync(userId);
            if (user is null || !user.TenantId.HasValue)
                return new List<StoreResponseDTO>();

            var query = _context.Stores
                .AsNoTracking()
                .Where(s => s.TenantId == user.TenantId.Value);

            // Employees only see the stores they are assigned to.
            var roles = await _userManager.GetRolesAsync(user);
            var isEmployeeOnly = roles.Contains("Employee")
                && !roles.Contains("Client")
                && !roles.Contains("Admin");

            if (isEmployeeOnly)
            {
                query = query.Where(s => s.Employees.Any(e => e.UserId == userId));
            }

            return await query
                .OrderBy(s => s.Name)
                .Select(s => new StoreResponseDTO
                {
                    Id = s.Id,
                    Name = s.Name,
                    TenantId = s.TenantId
                })
                .ToListAsync();
        }

        public async Task<StoreResponseDTO?> GetPublicStoreAsync(Guid storeId)
        {
            return await _context.Stores
                .AsNoTracking()
                .Where(s => s.Id == storeId)
                .Select(s => new StoreResponseDTO
                {
                    Id = s.Id,
                    Name = s.Name,
                    TenantId = s.TenantId
                })
                .FirstOrDefaultAsync();
        }

        public async Task<StoreResponseDTO?> GetByIdAsync(Guid id, string userId, bool isAdmin)
        {
            var query = _context.Stores.AsNoTracking().Where(s => s.Id == id);

            if (!isAdmin)
            {
                var user = await _userManager.FindByIdAsync(userId);
                if (user is null || !user.TenantId.HasValue) return null;
                query = query.Where(s => s.TenantId == user.TenantId.Value);

                if (await IsEmployeeOnlyAsync(user))
                {
                    query = query.Where(s =>
                        s.Employees.Any(e => e.UserId == userId));
                }
            }

            return await query
                .Select(s => new StoreResponseDTO
                {
                    Id = s.Id,
                    Name = s.Name,
                    TenantId = s.TenantId
                })
                .FirstOrDefaultAsync();
        }

        public async Task<bool> DeleteAsync(Guid id, string userId, bool isAdmin)
        {
            var query = _context.Stores.Where(s => s.Id == id);

            if (!isAdmin)
            {
                var user = await _userManager.FindByIdAsync(userId);
                if (user is null || !user.TenantId.HasValue) return false;
                query = query.Where(s => s.TenantId == user.TenantId.Value);
            }

            var store = await query.FirstOrDefaultAsync();
            if (store is null) return false;

            _context.Stores.Remove(store);
            await _context.SaveChangesAsync();
            return true;
        }

        // ── Employees ────────────────────────────────────────────────

        public async Task<List<EmployeeResponseDTO>?> GetEmployeesAsync(
            Guid storeId,
            string requesterId,
            bool isAdmin)
        {
            var store = await FindAccessibleStoreAsync(storeId, requesterId, isAdmin);
            if (store is null) return null;

            var rows = await (
                from employee in _context.RestaurantEmployees.AsNoTracking()
                join user in _context.Users on employee.UserId equals user.Id
                where employee.RestaurantId == storeId
                orderby employee.OrderRangeStart, user.FirstName, user.LastName
                select new
                {
                    employee.UserId,
                    employee.OrderRangeStart,
                    user.FirstName,
                    user.LastName,
                    user.Email,
                    user.UserName
                }).ToListAsync();

            if (rows.Count == 0) return new List<EmployeeResponseDTO>();

            var userIds = rows.Select(r => r.UserId).ToList();

            var roleRows = await (
                from userRole in _context.UserRoles
                join role in _context.Roles on userRole.RoleId equals role.Id
                where userIds.Contains(userRole.UserId)
                select new { userRole.UserId, role.Name }).ToListAsync();

            var rolesByUser = roleRows
                .GroupBy(r => r.UserId)
                .ToDictionary(
                    g => g.Key,
                    g => string.Join(", ", g.Select(r => r.Name).Where(n => !string.IsNullOrWhiteSpace(n))));

            return rows.Select(row => new EmployeeResponseDTO
            {
                UserId = row.UserId,
                FirstName = row.FirstName,
                LastName = row.LastName,
                Email = row.Email,
                UserName = row.UserName,
                Role = rolesByUser.TryGetValue(row.UserId, out var roles) && roles.Length > 0
                    ? roles
                    : "Employee",
                OrderRangeStart = row.OrderRangeStart,
                OrderRangeEnd = row.OrderRangeStart > 0
                    ? OrderRanges.EndFor(row.OrderRangeStart)
                    : 0
                // TemporaryPassword stays null here: the password is shown once, by the
                // response that created the account.
            }).ToList();
        }

        public async Task<EmployeeResponseDTO> AddEmployeeAsync(
            Guid storeId,
            AddStoreEmployeeDTO dto,
            string requesterId,
            bool isAdmin)
        {
            var store = await FindAccessibleStoreAsync(storeId, requesterId, isAdmin);
            if (store is null)
                throw new NotFoundException("Store not found.");

            var tenant = await GetWritableTenantAsync(store.TenantId);

            var employeeLimit = TenantLimits.For(tenant.Plan).Employees;

            var employeesUsed = await (
                from link in _context.RestaurantEmployees
                join tenantStore in _context.Stores on link.RestaurantId equals tenantStore.Id
                where tenantStore.TenantId == tenant.Id
                select link.UserId)
                .Distinct()
                .CountAsync();

            if (employeesUsed >= employeeLimit)
            {
                throw new BadRequestException(
                    $"The {tenant.Plan} plan allows {employeeLimit} employee(s). " +
                    "Remove someone or upgrade the plan.");
            }

            var email = dto.Email.Trim();

            return dto.CreateAccount
                ? await CreateEmployeeAccountAsync(store, email, dto)
                : await LinkExistingAccountAsync(store, email);
        }

        /// <summary>
        /// Onboards a new member of staff: the owner supplies the name and (optionally) a
        /// temporary password, and the API creates the account itself. The account is born
        /// with the <c>Employee</c> role and the owner's tenant, so the new hire signs in
        /// as staff instead of self-registering as a business owner.
        /// </summary>
        private async Task<EmployeeResponseDTO> CreateEmployeeAccountAsync(
            Store store,
            string email,
            AddStoreEmployeeDTO dto)
        {
            var firstName = dto.FirstName?.Trim();
            var lastName = dto.LastName?.Trim();

            if (string.IsNullOrWhiteSpace(firstName) || string.IsNullOrWhiteSpace(lastName))
            {
                throw new BadRequestException(
                    "First and last name are required to create an employee account.");
            }

            // Identity has RequireUniqueEmail, but checking first gives the owner a
            // message that points at the right action instead of a raw identity error.
            if (await _userManager.FindByEmailAsync(email) is not null)
            {
                throw new BadRequestException(
                    "An account already uses that email address. Link the existing account instead.");
            }

            var user = new AppUser
            {
                UserName = email,
                Email = email,
                FirstName = firstName,
                LastName = lastName,
                // Staff belong to the owner's workspace: that is what scopes their
                // store list, orders and push subscriptions.
                TenantId = store.TenantId,
                EmailConfirmed = true,
                IsActive = true
            };

            // The owner may type the password to hand over; when they leave it blank the
            // API generates one that satisfies the Identity policy, so onboarding never
            // fails on "password must contain a symbol".
            var password = string.IsNullOrWhiteSpace(dto.Password)
                ? GenerateTemporaryPassword()
                : dto.Password;

            var created = await _userManager.CreateAsync(user, password);
            if (!created.Succeeded)
                throw new BadRequestException(Describe(created));

            try
            {
                var role = await _userManager.AddToRoleAsync(user, "Employee");
                if (!role.Succeeded)
                    throw new BadRequestException(Describe(role));

                var rangeStart = await ReserveOrderRangeStartAsync(store.Id);

                _context.RestaurantEmployees.Add(new RestaurantEmployee
                {
                    UserId = user.Id,
                    RestaurantId = store.Id,
                    OrderRangeStart = rangeStart
                });

                await _context.SaveChangesAsync();
            }
            catch
            {
                // An account without the store link could sign in and see nothing, and the
                // owner would have no way to finish the job. Remove it instead.
                await _userManager.DeleteAsync(user);
                throw;
            }

            var assignedStart = await _context.RestaurantEmployees
                .AsNoTracking()
                .Where(e => e.UserId == user.Id && e.RestaurantId == store.Id)
                .Select(e => e.OrderRangeStart)
                .FirstOrDefaultAsync();

            return new EmployeeResponseDTO
            {
                UserId = user.Id,
                FirstName = user.FirstName,
                LastName = user.LastName,
                Email = user.Email,
                UserName = user.UserName,
                Role = "Employee",
                OrderRangeStart = assignedStart,
                OrderRangeEnd = assignedStart > 0 ? OrderRanges.EndFor(assignedStart) : 0,
                // Returned exactly once, right after creation, for the owner to hand over.
                TemporaryPassword = password
            };
        }

        /// <summary>
        /// Links an account that already exists (typically created by a platform
        /// administrator) to the store and makes it staff.
        /// </summary>
        private async Task<EmployeeResponseDTO> LinkExistingAccountAsync(Store store, string email)
        {
            var target = await _userManager.FindByEmailAsync(email);
            if (target is null)
                throw new NotFoundException("No registered account uses that email address.");

            if (target.TenantId.HasValue && target.TenantId.Value != store.TenantId)
                throw new BadRequestException("That account belongs to another business.");

            var alreadyEmployee = await _context.RestaurantEmployees
                .AnyAsync(e => e.RestaurantId == store.Id && e.UserId == target.Id);

            if (alreadyEmployee)
                throw new BadRequestException("That account is already an employee of this store.");

            // First assignment: attach the staff member to the boss's tenant.
            if (!target.TenantId.HasValue)
            {
                target.TenantId = store.TenantId;

                var update = await _userManager.UpdateAsync(target);
                if (!update.Succeeded)
                {
                    throw new InvalidOperationException(string.Join(
                        " ",
                        update.Errors.Select(e => e.Description)));
                }
            }

            // Staff are Employees; platform administrators keep their role.
            var isPlatformAdmin = await _userManager.IsInRoleAsync(target, "Admin");
            if (!isPlatformAdmin)
            {
                var currentRoles = await _userManager.GetRolesAsync(target);

                var rolesToRemove = currentRoles.Where(r => r != "Employee").ToList();
                if (rolesToRemove.Count > 0)
                {
                    var removeResult = await _userManager.RemoveFromRolesAsync(target, rolesToRemove);
                    if (!removeResult.Succeeded)
                    {
                        throw new InvalidOperationException(string.Join(
                            " ",
                            removeResult.Errors.Select(e => e.Description)));
                    }
                }

                if (!currentRoles.Contains("Employee"))
                {
                    var addResult = await _userManager.AddToRoleAsync(target, "Employee");
                    if (!addResult.Succeeded)
                    {
                        throw new InvalidOperationException(string.Join(
                            " ",
                            addResult.Errors.Select(e => e.Description)));
                    }
                }
            }

            var rangeStart = await ReserveOrderRangeStartAsync(store.Id);

            _context.RestaurantEmployees.Add(new RestaurantEmployee
            {
                UserId = target.Id,
                RestaurantId = store.Id,
                OrderRangeStart = rangeStart
            });

            await _context.SaveChangesAsync();

            return new EmployeeResponseDTO
            {
                UserId = target.Id,
                FirstName = target.FirstName,
                LastName = target.LastName,
                Email = target.Email,
                UserName = target.UserName,
                Role = isPlatformAdmin ? "Admin" : "Employee",
                OrderRangeStart = rangeStart,
                OrderRangeEnd = OrderRanges.EndFor(rangeStart)
            };
        }

        /// <summary>
        /// A password that always satisfies the Identity policy in Program.cs: 14
        /// characters, with at least one letter, one digit and one symbol. Uses the
        /// cryptographic RNG because this value is handed to a person and typed back.
        /// </summary>
        private static string GenerateTemporaryPassword()
        {
            const string letters = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz";
            const string digits = "23456789";
            const string symbols = "!@#$%?&*";
            const string all = letters + digits + symbols;

            var chars = new char[14];
            chars[0] = Pick(letters);
            chars[1] = Pick(digits);
            chars[2] = Pick(symbols);
            for (var index = 3; index < chars.Length; index++)
                chars[index] = Pick(all);

            // Shuffle so the guaranteed digit and symbol are not stuck in set positions.
            RandomNumberGenerator.Shuffle(chars.AsSpan());

            return new string(chars);

            static char Pick(string source) => source[RandomNumberGenerator.GetInt32(source.Length)];
        }

        /// <summary>One readable message out of the Identity error list.</summary>
        private static string Describe(IdentityResult result) =>
            string.Join(" ", result.Errors.Select(error => error.Description));

        public async Task<bool> RemoveEmployeeAsync(
            Guid storeId,
            string employeeUserId,
            string requesterId,
            bool isAdmin)
        {
            var store = await FindAccessibleStoreAsync(storeId, requesterId, isAdmin);
            if (store is null) return false;

            var link = await _context.RestaurantEmployees
                .FirstOrDefaultAsync(e => e.RestaurantId == storeId && e.UserId == employeeUserId);

            if (link is null) return false;

            // Only the store assignment is removed: the account and its tenant stay intact.
            _context.RestaurantEmployees.Remove(link);
            await _context.SaveChangesAsync();
            return true;
        }

        /// <summary>Next free 30-number block for a new employee of this store.</summary>
        private async Task<int> ReserveOrderRangeStartAsync(Guid storeId)
        {
            var usedStarts = await _context.RestaurantEmployees
                .AsNoTracking()
                .Where(e => e.RestaurantId == storeId)
                .Select(e => e.OrderRangeStart)
                .ToListAsync();

            return OrderRanges.NextFreeStart(usedStarts)
                ?? throw new BadRequestException(
                    "This store has no free order number range. Remove an employee or upgrade the plan.");
        }

        /// <summary>
        /// Loads the workspace and enforces the plan: a suspended subscription may
        /// keep its data, but it cannot create new records. Throws so the
        /// controller can answer 400 with a message the owner can act on.
        /// </summary>
        private async Task<Tenant> GetWritableTenantAsync(Guid tenantId)
        {
            var tenant = await _context.Tenants
                .AsNoTracking()
                .FirstOrDefaultAsync(t => t.Id == tenantId)
                ?? throw new BadRequestException("Your account has no workspace.");

            if (!TenantLimits.IsWritable(tenant.Status))
            {
                throw new BadRequestException(
                    "This workspace is suspended. Restore the subscription to keep making changes.");
            }

            return tenant;
        }

        private async Task<Store?> FindAccessibleStoreAsync(Guid storeId, string requesterId, bool isAdmin)
        {
            var query = _context.Stores.AsNoTracking().Where(s => s.Id == storeId);

            if (!isAdmin)
            {
                var requester = await _userManager.FindByIdAsync(requesterId);
                if (requester is null || !requester.TenantId.HasValue) return null;
                query = query.Where(s => s.TenantId == requester.TenantId.Value);

                // Staff only reach the stores they are assigned to, exactly like
                // the order board and the dashboard.
                if (await IsEmployeeOnlyAsync(requester))
                {
                    query = query.Where(s =>
                        s.Employees.Any(e => e.UserId == requesterId));
                }
            }

            return await query.FirstOrDefaultAsync();
        }

        private async Task<bool> IsEmployeeOnlyAsync(AppUser user)
        {
            var roles = await _userManager.GetRolesAsync(user);

            return roles.Contains("Employee")
                && !roles.Contains("Client")
                && !roles.Contains("Admin");
        }
    }
}