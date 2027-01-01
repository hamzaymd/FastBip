using FastBip.Data;
using FastBip.DTOs.Store;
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
                StoreCount: 0,
                HasLogo: false,
                LogoUpdatedAt: null,
                WebsiteUrl: null,
                InstagramUrl: null));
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

        public async Task<List<StoreResponseDTO>?> GetStoresAsync(Guid tenantId)
        {
            var exists = await _context.Tenants.AnyAsync(t => t.Id == tenantId);
            if (!exists) return null;

            return await _context.Stores
                .AsNoTracking()
                .Where(s => s.TenantId == tenantId)
                .OrderBy(s => s.Name)
                .Select(s => new StoreResponseDTO
                {
                    Id = s.Id,
                    Name = s.Name,
                    TenantId = s.TenantId
                })
                .ToListAsync();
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
                StoreCount: 0,
                HasLogo: false,
                LogoUpdatedAt: null,
                WebsiteUrl: null,
                InstagramUrl: null));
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

        // ── Branding (logo) ─────────────────────────────────────

        private const int MaxLogoBytes = 1024 * 1024;

        public async Task<TenantBrandingDTO?> GetBrandingAsync(Guid tenantId)
        {
            var row = await _context.Tenants
                .AsNoTracking()
                .Where(t => t.Id == tenantId)
                .Select(t => new
                {
                    t.Id,
                    t.Name,
                    HasLogo = t.Logo != null,
                    t.LogoUpdatedAt,
                    t.WebsiteUrl,
                    t.InstagramUrl
                })
                .FirstOrDefaultAsync();

            return row is null
                ? null
                : new TenantBrandingDTO
                {
                    TenantId = row.Id,
                    TenantName = row.Name,
                    LogoUrl = TenantBrandingUrls.Logo(row.Id, row.HasLogo, row.LogoUpdatedAt),
                    WebsiteUrl = row.WebsiteUrl,
                    InstagramUrl = row.InstagramUrl
                };
        }

        public async Task<TenantBrandingDTO?> GetBrandingForUserAsync(string userId)
        {
            var tenantId = await _context.Users
                .AsNoTracking()
                .Where(u => u.Id == userId)
                .Select(u => u.TenantId)
                .FirstOrDefaultAsync();

            return tenantId is null ? null : await GetBrandingAsync(tenantId.Value);
        }

        public async Task<StoreBrandingDTO?> GetStoreBrandingAsync(Guid storeId)
        {
            var row = await _context.Stores
                .AsNoTracking()
                .Where(s => s.Id == storeId)
                .Select(s => new
                {
                    s.Name,
                    s.TenantId,
                    TenantName = s.Tenant.Name,
                    HasLogo = s.Tenant.Logo != null,
                    s.Tenant.LogoUpdatedAt,
                    s.Tenant.WebsiteUrl,
                    s.Tenant.InstagramUrl
                })
                .FirstOrDefaultAsync();

            return row is null
                ? null
                : new StoreBrandingDTO
                {
                    StoreName = row.Name,
                    TenantId = row.TenantId,
                    TenantName = row.TenantName,
                    LogoUrl = TenantBrandingUrls.Logo(
                        row.TenantId,
                        row.HasLogo,
                        row.LogoUpdatedAt),
                    WebsiteUrl = row.WebsiteUrl,
                    InstagramUrl = row.InstagramUrl
                };
        }

        public async Task<byte[]?> GetLogoAsync(Guid tenantId) =>
            await _context.Tenants
                .AsNoTracking()
                .Where(t => t.Id == tenantId && t.Logo != null)
                .Select(t => t.Logo)
                .FirstOrDefaultAsync();

        public async Task<TenantResponseDTO?> SetLogoAsync(Guid tenantId, string imageBase64)
        {
            var raw = (imageBase64 ?? string.Empty).Trim();
            var comma = raw.IndexOf(',');

            if (raw.StartsWith("data:", StringComparison.OrdinalIgnoreCase) && comma >= 0)
                raw = raw[(comma + 1)..];

            byte[] bytes;

            try
            {
                bytes = Convert.FromBase64String(raw);
            }
            catch (FormatException)
            {
                throw new BadRequestException("The logo must be a PNG image.");
            }

            var isPng = bytes.Length > 8
                && bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47
                && bytes[4] == 0x0D && bytes[5] == 0x0A && bytes[6] == 0x1A && bytes[7] == 0x0A;

            if (!isPng)
                throw new BadRequestException("The logo must be a PNG image.");

            if (bytes.Length > MaxLogoBytes)
                throw new BadRequestException("The logo image is too large. Use an image under 1 MB.");

            var tenant = await _context.Tenants.FirstOrDefaultAsync(t => t.Id == tenantId);
            if (tenant is null) return null;

            tenant.Logo = bytes;
            tenant.LogoUpdatedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();

            return await GetTenantByIdAsync(tenantId);
        }

        public async Task<TenantResponseDTO?> RemoveLogoAsync(Guid tenantId)
        {
            var tenant = await _context.Tenants.FirstOrDefaultAsync(t => t.Id == tenantId);
            if (tenant is null) return null;

            tenant.Logo = null;
            tenant.LogoUpdatedAt = null;
            await _context.SaveChangesAsync();

            return await GetTenantByIdAsync(tenantId);
        }

        private const int MaxLinkLength = 300;

        /// <summary>Blank clears the link; anything else must be an http(s) URL.</summary>
        private static string? NormalizeLink(string? raw, string field)
        {
            var value = (raw ?? string.Empty).Trim();

            if (value.Length == 0)
                return null;

            if (value.Length > MaxLinkLength
                || !Uri.TryCreate(value, UriKind.Absolute, out var uri)
                || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
                || string.IsNullOrWhiteSpace(uri.Host))
            {
                throw new BadRequestException(
                    $"{field} must be a valid http:// or https:// link under 300 characters.");
            }

            return value;
        }

        public async Task<TenantResponseDTO?> SetSocialLinksAsync(
            Guid tenantId,
            TenantSocialLinksDTO dto)
        {
            var tenant = await _context.Tenants.FirstOrDefaultAsync(t => t.Id == tenantId);
            if (tenant is null) return null;

            tenant.WebsiteUrl = NormalizeLink(dto.WebsiteUrl, "Website link");
            tenant.InstagramUrl = NormalizeLink(dto.InstagramUrl, "Instagram link");
            await _context.SaveChangesAsync();

            return await GetTenantByIdAsync(tenantId);
        }

        // ── helper ────────────────────────────────────────────────

        /// <summary>Counts only, so a tenant list never loads its users, stores or logo.</summary>
        private sealed record TenantRow(
            Guid Id,
            string Name,
            TenantPlan Plan,
            SubscriptionStatus Status,
            DateTime? TrialEndsAt,
            int UserCount,
            int StoreCount,
            bool HasLogo,
            DateTime? LogoUpdatedAt,
            string? WebsiteUrl,
            string? InstagramUrl);

        private static IQueryable<TenantRow> Rows(IQueryable<Tenant> tenants) =>
            tenants.Select(t => new TenantRow(
                t.Id,
                t.Name,
                t.Plan,
                t.Status,
                t.TrialEndsAt,
                t.Users.Count(),
                t.Stores.Count(),
                t.Logo != null,
                t.LogoUpdatedAt,
                t.WebsiteUrl,
                t.InstagramUrl));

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
                EmployeeLimit = limits.Employees,
                LogoUrl = TenantBrandingUrls.Logo(row.Id, row.HasLogo, row.LogoUpdatedAt),
                WebsiteUrl = row.WebsiteUrl,
                InstagramUrl = row.InstagramUrl
            };
        }
    }
}