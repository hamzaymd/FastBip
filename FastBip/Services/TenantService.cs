using FastBip.Data;
using FastBip.DTOs.Tenant;
using FastBip.Errors;
using FastBip.Models;
using FastBip.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace FastBip.Services
{
    public class TenantService : ITenantService
    {
        /// <summary>Trial length for workspaces created outside signup.</summary>
        private const int TrialDays = 14;

        private readonly ApplicationDbContext _context;

        public TenantService(ApplicationDbContext context) => _context = context;

        // ── Reads (unchanged) ────────────────────────────────────

        // Limits depend on the plan, which SQL cannot translate, so the counts are
        // projected first and mapped to the DTO in memory.
        public async Task<TenantResponseDTO?> GetTenantByIdAsync(Guid id)
        {
            var row = await Rows(_context.Tenants.AsNoTracking().Where(t => t.Id == id))
                .FirstOrDefaultAsync();

            return row is null ? null : ToDto(row);
        }

        public async Task<TenantResponseDTO?> GetTenantByUserIdAsync(string userId)
        {
            var row = await Rows(_context.Tenants
                    .AsNoTracking()
                    .Where(t => t.Users.Any(u => u.Id == userId)))
                .FirstOrDefaultAsync();

            return row is null ? null : ToDto(row);
        }

        public async Task<List<TenantResponseDTO>> GetAllTenantsAsync() =>
            (await Rows(_context.Tenants.AsNoTracking().OrderBy(t => t.Name)).ToListAsync())
                .Select(ToDto)
                .ToList();

        // ── Admin: create empty tenant ───────────────────────────

        public async Task<TenantResponseDTO> CreateTenantAsync(CreateTenantDTO dto)
        {
            // An administrator creates a paying workspace: no trial to expire.
            var tenant = new Tenant
            {
                Id = Guid.NewGuid(),
                Name = dto.Name.Trim(),
                Plan = TenantPlan.Starter,
                Status = SubscriptionStatus.Active,
                CreatedAt = DateTime.UtcNow
            };

            _context.Tenants.Add(tenant);

            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                throw new BadRequestException(
                    "A workspace with that name already exists.");
            }

            return ToDto(new TenantRow(
                tenant.Id,
                tenant.Name,
                tenant.Plan,
                tenant.Status,
                tenant.TrialEndsAt,
                UserCount: 0,
                StoreCount: 0));
        }

        // ── Admin: assign / unassign a user ──────────────────────

        public async Task<bool> AssignUserToTenantAsync(Guid tenantId, string userId)
        {
            var tenantExists = await _context.Tenants.AnyAsync(t => t.Id == tenantId);
            if (!tenantExists) return false;

            var user = await _context.Users.FindAsync(userId);
            if (user is null) return false;

            user.TenantId = tenantId;   // re-assigns if user already had a tenant
            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<bool> RemoveUserFromTenantAsync(Guid tenantId, string userId)
        {
            var user = await _context.Users.FindAsync(userId);
            if (user is null || user.TenantId != tenantId) return false;

            user.TenantId = null;
            await _context.SaveChangesAsync();
            return true;
        }

        // ── Self-service: user creates their own tenant ──────────

        public async Task<TenantResponseDTO?> AddTenantForUserAsync(string userId, AddTenantDTO dto)
        {
            var user = await _context.Users.FindAsync(userId);
            if (user is null) return null;
            if (user.TenantId.HasValue) return null;   // already has a tenant

            // Legacy accounts created before signup included a workspace.
            var now = DateTime.UtcNow;

            var tenant = new Tenant
            {
                Id = Guid.NewGuid(),
                Name = dto.Name.Trim(),
                Plan = TenantPlan.Trial,
                Status = SubscriptionStatus.Trialing,
                TrialEndsAt = now.AddDays(TrialDays),
                CreatedAt = now
            };

            user.TenantId = tenant.Id;
            _context.Tenants.Add(tenant);

            try { await _context.SaveChangesAsync(); }
            catch (DbUpdateException) { return null; }

            return ToDto(new TenantRow(
                tenant.Id,
                tenant.Name,
                tenant.Plan,
                tenant.Status,
                tenant.TrialEndsAt,
                UserCount: 1,
                StoreCount: 0));
        }

        // ── Update / delete (unchanged) ──────────────────────────

        public async Task<TenantResponseDTO?> UpdateTenantAsync(Guid id, UpdateTenantDTO dto)
        {
            var tenant = await _context.Tenants.FirstOrDefaultAsync(t => t.Id == id);
            if (tenant is null) return null;

            tenant.Name = dto.Name.Trim();

            if (!string.IsNullOrWhiteSpace(dto.Plan))
            {
                if (!Enum.TryParse<TenantPlan>(dto.Plan.Trim(), ignoreCase: true, out var plan)
                    || !Enum.IsDefined(plan))
                {
                    throw new BadRequestException(
                        "Unknown plan. Use Trial, Starter or Pro.");
                }

                if (tenant.Plan != plan)
                {
                    tenant.Plan = plan;

                    // A paid plan is active immediately; moving back to Trial
                    // restarts the trial window when none is left.
                    if (plan == TenantPlan.Trial)
                    {
                        tenant.Status = SubscriptionStatus.Trialing;
                        tenant.TrialEndsAt ??= DateTime.UtcNow.AddDays(TrialDays);
                    }
                    else
                    {
                        tenant.Status = SubscriptionStatus.Active;
                        tenant.TrialEndsAt = null;
                    }
                }
            }

            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                throw new BadRequestException(
                    "A workspace with that name already exists.");
            }

            return await GetTenantByIdAsync(id);
        }

        public async Task<bool> DeleteTenantAsync(Guid id)
        {
            var tenant = await _context.Tenants.FirstOrDefaultAsync(t => t.Id == id);
            if (tenant is null) return false;

            var hasUsers = await _context.Users.AnyAsync(u => u.TenantId == id);
            var hasStores = await _context.Stores.AnyAsync(s => s.TenantId == id);
            if (hasUsers || hasStores) return false;

            _context.Tenants.Remove(tenant);
            await _context.SaveChangesAsync();
            return true;
        }

        // ── helper ────────────────────────────────────────────────

        /// <summary>Counts only, so a tenant list never loads its users or stores.</summary>
        private sealed record TenantRow(
            Guid Id,
            string Name,
            TenantPlan Plan,
            SubscriptionStatus Status,
            DateTime? TrialEndsAt,
            int UserCount,
            int StoreCount);

        private static IQueryable<TenantRow> Rows(IQueryable<Tenant> tenants) =>
            tenants.Select(t => new TenantRow(
                t.Id,
                t.Name,
                t.Plan,
                t.Status,
                t.TrialEndsAt,
                t.Users.Count(),
                t.Stores.Count()));

        private static TenantResponseDTO ToDto(TenantRow row)
        {
            var limits = TenantLimits.For(row.Plan);

            return new TenantResponseDTO
            {
                Id = row.Id,
                Name = row.Name,
                UserCount = row.UserCount,
                StoreCount = row.StoreCount,
                Plan = row.Plan.ToString(),
                Status = row.Status.ToString(),
                TrialEndsAt = row.TrialEndsAt,
                StoreLimit = limits.Stores,
                EmployeeLimit = limits.Employees
            };
        }
    }
}