using FastBip.Data;
using FastBip.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

// Copies an existing SQL Server database into the PostgreSQL one.
//
//   dotnet run --project tools/FastBip.AccountMigration -- \
//     "Server=LEGION\SQLEXPRESS;Database=FastBip;Trusted_Connection=True;TrustServerCertificate=True;" \
//     "Host=localhost;Port=5432;Database=FastBip;Username=fastbip;Password=..." \
//     [--dry-run]
//
// What is copied: workspaces, accounts (with their Identity password hashes, so
// existing passwords keep working), stores, employee assignments and role
// assignments. What is not: orders and push subscriptions — orders expire after
// 24 hours and a push subscription belongs to one specific browser.
//
// Re-running is safe: rows that already exist (same Id) are skipped.

var sourceConnection = args.ElementAtOrDefault(0);
var targetConnection = args.ElementAtOrDefault(1);
var dryRun = args.Contains("--dry-run");

if (string.IsNullOrWhiteSpace(sourceConnection) || string.IsNullOrWhiteSpace(targetConnection))
{
    Console.Error.WriteLine(
        """
        Copies accounts from the old SQL Server database into the new PostgreSQL one.

          dotnet run --project tools/FastBip.AccountMigration -- "<source>" "<target>" [--dry-run]

        Passwords are copied as Identity hashes, so existing credentials keep working.
        """);
    return 1;
}

await using var source = new ApplicationDbContext(
    new DbContextOptionsBuilder<ApplicationDbContext>()
        .UseSqlServer(sourceConnection)
        .Options);

await using var target = new ApplicationDbContext(
    new DbContextOptionsBuilder<ApplicationDbContext>()
        .UseNpgsql(targetConnection)
        .Options);

Console.WriteLine(dryRun ? "DRY RUN — nothing will be written." : "Migrating accounts…");

// The target must have its schema; Migrate is a no-op when it is up to date.
if (!dryRun)
    await target.Database.MigrateAsync();

// ── Read the source ───────────────────────────────────────────────────────
var tenants = await source.Tenants.AsNoTracking().ToListAsync();
var stores = await source.Stores.AsNoTracking().ToListAsync();
var users = await source.Users.AsNoTracking().ToListAsync();
var employees = await source.RestaurantEmployees.AsNoTracking().ToListAsync();
var roles = await source.Roles.AsNoTracking().ToListAsync();
var userRoles = await source.UserRoles.AsNoTracking().ToListAsync();

Console.WriteLine(
    $"Source: {tenants.Count} workspace(s), {users.Count} account(s), {stores.Count} store(s), " +
    $"{roles.Count} role(s).");

// ── Work out what is already there ────────────────────────────────────────
var knownTenants = (await target.Tenants.Select(row => row.Id).ToListAsync()).ToHashSet();
var knownStores = (await target.Stores.Select(row => row.Id).ToListAsync()).ToHashSet();
var knownUsers = (await target.Users.Select(row => row.Id).ToListAsync()).ToHashSet();

var newTenants = tenants.Where(row => !knownTenants.Contains(row.Id)).ToList();
var newStores = stores.Where(row => !knownStores.Contains(row.Id)).ToList();
var newUsers = users.Where(row => !knownUsers.Contains(row.Id)).ToList();

// ── Write ─────────────────────────────────────────────────────────────────
if (!dryRun)
{
    target.Tenants.AddRange(newTenants.Select(tenant => new Tenant
    {
        Id = tenant.Id,
        Name = tenant.Name,
        Plan = tenant.Plan,
        Status = tenant.Status,
        TrialEndsAt = UtcOrNull(tenant.TrialEndsAt),
        CreatedAt = UtcTime(tenant.CreatedAt)
    }));

    target.Stores.AddRange(newStores.Select(store => new Store
    {
        Id = store.Id,
        Name = store.Name,
        TenantId = store.TenantId
    }));

    // TenantId is copied as-is; every user of a workspace we just inserted can
    // therefore keep pointing at it.
    target.Users.AddRange(newUsers.Select(user => new AppUser
    {
        Id = user.Id,
        UserName = user.UserName,
        NormalizedUserName = user.NormalizedUserName,
        Email = user.Email,
        NormalizedEmail = user.NormalizedEmail,
        EmailConfirmed = user.EmailConfirmed,
        // Identity password hashes are PBKDF2 strings: they do not depend on the
        // database engine, so sign-in keeps working with the same password.
        PasswordHash = user.PasswordHash,
        SecurityStamp = user.SecurityStamp,
        ConcurrencyStamp = user.ConcurrencyStamp,
        PhoneNumber = user.PhoneNumber,
        PhoneNumberConfirmed = user.PhoneNumberConfirmed,
        TwoFactorEnabled = user.TwoFactorEnabled,
        LockoutEnd = user.LockoutEnd,
        LockoutEnabled = user.LockoutEnabled,
        AccessFailedCount = user.AccessFailedCount,
        FirstName = user.FirstName,
        LastName = user.LastName,
        TenantId = user.TenantId,
        CreatedAt = UtcTime(user.CreatedAt),
        IsActive = user.IsActive,
        IsDeactivated = user.IsDeactivated
    }));

    // Workspaces → stores → accounts first, so the foreign keys exist.
    await target.SaveChangesAsync();

    var tenantIds = new HashSet<Guid>(await target.Tenants.Select(row => row.Id).ToListAsync());
    var storeIds = new HashSet<Guid>(await target.Stores.Select(row => row.Id).ToListAsync());
    var userIds = new HashSet<string>(await target.Users.Select(row => row.Id).ToListAsync());

    // Composite primary key: a re-run must not try to insert the same link twice.
    var existingLinks = await target.RestaurantEmployees
        .Select(row => new { row.UserId, row.RestaurantId, row.OrderRangeStart })
        .ToListAsync();

    var existingEmployeeLinks = existingLinks
        .Select(row => (row.UserId, row.RestaurantId))
        .ToHashSet();

    var usedRangeStarts = existingLinks
        .GroupBy(row => row.RestaurantId)
        .ToDictionary(
            group => group.Key,
            group => group.Select(row => row.OrderRangeStart).ToList());

    var newEmployeeLinks = employees
        .Where(link => userIds.Contains(link.UserId)
            && storeIds.Contains(link.RestaurantId)
            && !existingEmployeeLinks.Contains((link.UserId, link.RestaurantId)))
        .ToList();

    foreach (var group in newEmployeeLinks.GroupBy(link => link.RestaurantId))
    {
        if (!usedRangeStarts.TryGetValue(group.Key, out var usedStarts))
        {
            usedStarts = new List<int>();
            usedRangeStarts[group.Key] = usedStarts;
        }

        foreach (var link in group)
        {
            var rangeStart = FastBip.Services.OrderRanges.NextFreeStart(usedStarts)
                ?? throw new InvalidOperationException(
                    "This store has no free order number range. Remove an employee or upgrade the plan.");

            usedStarts.Add(rangeStart);

            target.RestaurantEmployees.Add(new RestaurantEmployee
            {
                UserId = link.UserId,
                RestaurantId = link.RestaurantId,
                OrderRangeStart = rangeStart
            });
        }
    }

    // Role rows are created by the API on startup, but this tool may run before
    // the app: make sure every role name exists, then map by name rather than by
    // the old role id.
    var targetRoles = await target.Roles.ToListAsync();

    foreach (var role in roles)
    {
        if (targetRoles.All(row => row.Name != role.Name))
        {
            var created = new IdentityRole(role.Name!)
            {
                Id = role.Id,
                NormalizedName = role.NormalizedName
            };

            target.Roles.Add(created);
            targetRoles.Add(created);
        }
    }

    await target.SaveChangesAsync();

    var roleIdByName = targetRoles
        .Where(row => row.Name is not null)
        .ToDictionary(row => row.Name!, row => row.Id);

    var sourceRoleNameById = roles.ToDictionary(row => row.Id, row => row.Name!);

    var existingLinks = (await target.UserRoles
            .Select(row => new { row.UserId, row.RoleId })
            .ToListAsync())
        .Select(row => (row.UserId, row.RoleId))
        .ToHashSet();

    foreach (var link in userRoles)
    {
        if (!sourceRoleNameById.TryGetValue(link.RoleId, out var roleName)
            || !roleIdByName.TryGetValue(roleName, out var targetRoleId)
            || !userIds.Contains(link.UserId)
            || existingLinks.Contains((link.UserId, targetRoleId)))
        {
            continue;
        }

        target.UserRoles.Add(new IdentityUserRole<string>
        {
            UserId = link.UserId,
            RoleId = targetRoleId
        });
    }

    await target.SaveChangesAsync();

    Console.WriteLine(
        $"Copied {newTenants.Count} workspace(s), {newUsers.Count} account(s), " +
        $"{newStores.Count} store(s), {newEmployeeLinks.Count} employee link(s), " +
        $"{tenantIds.Count} workspace(s) present.");
    Console.WriteLine("Existing passwords are unchanged — sign in with the same credentials.");
}
else
{
    Console.WriteLine(
        $"Would copy {newTenants.Count} workspace(s), {newUsers.Count} account(s), " +
        $"{newStores.Count} store(s), {employees.Count} employee link(s).");
}

return 0;

// The app writes every timestamp as UTC, but SQL Server hands them back with
// Kind=Unspecified, which Npgsql refuses for `timestamp with time zone`.
static DateTime UtcTime(DateTime value) => DateTime.SpecifyKind(value, DateTimeKind.Utc);

static DateTime? UtcOrNull(DateTime? value) =>
    value is null ? null : DateTime.SpecifyKind(value.Value, DateTimeKind.Utc);
