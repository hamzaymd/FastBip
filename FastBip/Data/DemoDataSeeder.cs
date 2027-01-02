using System.Security.Cryptography;
using System.Text;
using FastBip.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace FastBip.Data;

/// <summary>
/// Fills the demo build with a workspace that is ready to show: an owner, a
/// staff account, two stores and orders in different states. Idempotent — it
/// only seeds while its tenant is missing, so a restart keeps whatever a
/// visitor created. Enabled by Demo:Enabled, which only the demo image sets.
/// </summary>
public static class DemoDataSeeder
{
    private const string WorkspaceName = "Demo Bistro";

    public static async Task SeedAsync(IServiceProvider services, ILogger logger)
    {
        var configuration = services.GetRequiredService<IConfiguration>();
        var context = services.GetRequiredService<ApplicationDbContext>();

        if (await context.Tenants.AnyAsync(tenant => tenant.Name == WorkspaceName))
            return;

        var ownerEmail = configuration["Demo:OwnerEmail"] ?? "demo@fastbip.dev";
        var employeeEmail = configuration["Demo:EmployeeEmail"] ?? "staff@fastbip.dev";
        var password = configuration["Demo:Password"] ?? "DemoFastBip!2026";

        var userManager = services.GetRequiredService<UserManager<AppUser>>();
        var now = DateTime.UtcNow;

        var tenant = new Tenant
        {
            Id = Guid.NewGuid(),
            Name = WorkspaceName,
            Plan = TenantPlan.Pro,
            Status = SubscriptionStatus.Active,
            CreatedAt = now
        };

        context.Tenants.Add(tenant);

        var downtown = new Store
        {
            Id = Guid.NewGuid(),
            Name = "Demo Bistro — Downtown",
            TenantId = tenant.Id
        };

        var airport = new Store
        {
            Id = Guid.NewGuid(),
            Name = "Demo Bistro — Airport",
            TenantId = tenant.Id
        };

        context.Stores.AddRange(downtown, airport);

        var owner = await CreateUserAsync(
            userManager, ownerEmail, password, "Nadia", "Belkacem", "Client", tenant.Id);

        var employee = await CreateUserAsync(
            userManager, employeeEmail, password, "Karim", "Haddad", "Employee", tenant.Id);

        // The staff account only sees the store it is assigned to, which is the
        // tenant scoping the app is meant to demonstrate.
        context.RestaurantEmployees.Add(new RestaurantEmployee
        {
            UserId = employee.Id,
            RestaurantId = downtown.Id,
            OrderRangeStart = FastBip.Services.OrderRanges.FirstStart
        });

        // Dashboard mockup data: a day of service per store, so the KPI cards,
        // hourly chart and averages are populated the moment the demo opens.
        // Orders alternate between the owner and the staff account so the board
        // shows who took what, exactly like a real shift.
        var takers = new[]
        {
            (Id: owner.Id, Name: "Nadia Belkacem"),
            (Id: employee.Id, Name: "Karim Haddad")
        };

        context.Orders.AddRange(
            BuildDemoOrders(downtown.Id, "downtown", seed: 11, history: 22, now, takers));

        context.Orders.AddRange(
            BuildDemoOrders(airport.Id, "airport", seed: 47, history: 15, now, takers));

        await context.SaveChangesAsync();

        // Never log the demo password: logs can outlive the demo deployment.
        logger.LogInformation(
            "Demo workspace seeded. Owner {Owner}, staff {Employee}.",
            ownerEmail, employeeEmail);
    }

    /// <summary>
    /// Deterministic order history: four orders still in the queue plus completed
    /// and cancelled ones spread over the last ~22 hours, clustered around lunch
    /// and dinner so the hourly chart shows two real peaks.
    /// </summary>
    private static List<Order> BuildDemoOrders(
        Guid storeId,
        string slug,
        int seed,
        int history,
        DateTime now,
        (string Id, string Name)[] takers)
    {
        var orders = new List<Order>();
        var number = 1;

        var queue = new[]
        {
            (MinutesAgo: 3, Status: OrderStatus.Pending, PrepMinutes: (int?)null),
            (MinutesAgo: 8, Status: OrderStatus.Preparing, PrepMinutes: null),
            (MinutesAgo: 16, Status: OrderStatus.Pending, PrepMinutes: null),
            (MinutesAgo: 24, Status: OrderStatus.Ready, PrepMinutes: 14)
        };

        foreach (var (minutesAgo, status, prepMinutes) in queue)
        {
            orders.Add(NewOrder(
                storeId,
                slug,
                number++,
                status,
                now.AddMinutes(-minutesAgo),
                prepMinutes,
                takers[(number - 1) % takers.Length]));
        }

        var random = new Random(seed);

        for (var index = 0; index < history; index++)
        {
            var roll = random.Next(100);

            var hoursAgo = roll < 30
                ? 1.5 + random.NextDouble() * 2       // dinner
                : roll < 55
                    ? 6 + random.NextDouble() * 2     // lunch
                    : 9 + random.NextDouble() * 13;   // quiet hours

            var created = now.AddHours(-hoursAgo);
            var cancelled = random.Next(100) < 7;
            var prepMinutes = 7 + random.Next(12);

            orders.Add(NewOrder(
                storeId,
                slug,
                number++,
                cancelled ? OrderStatus.Cancelled : OrderStatus.Completed,
                created,
                cancelled ? null : prepMinutes,
                takers[(number - 1) % takers.Length]));
        }

        return orders;
    }

    private static Order NewOrder(
        Guid storeId,
        string slug,
        int number,
        OrderStatus status,
        DateTime createdAt,
        int? prepMinutes,
        (string Id, string Name) takenBy)
    {
        var orderNumber = number.ToString();

        // Readable tokens on purpose so the public tracking page can be shared as
        // a link; real orders still get random tokens.
        var token = $"demo-{slug}-{orderNumber}";

        return new Order
        {
            Id = Guid.NewGuid(),
            StoreId = storeId,
            OrderNumber = orderNumber,
            Status = status,
            CustomerToken = token,
            CustomerTokenHash = HashToken(token),
            CreatedAt = createdAt,
            ReadyAt = prepMinutes is null ? null : createdAt.AddMinutes(prepMinutes.Value),
            TakenByUserId = takenBy.Id,
            TakenByName = takenBy.Name,
            // Retention deletes orders after 24h; keep the seeded ones inside it.
            ExpiresAt = createdAt.AddHours(24)
        };
    }

    private static async Task<AppUser> CreateUserAsync(
        UserManager<AppUser> userManager,
        string email,
        string password,
        string firstName,
        string lastName,
        string role,
        Guid tenantId)
    {
        var user = new AppUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            FirstName = firstName,
            LastName = lastName,
            TenantId = tenantId,
            CreatedAt = DateTime.UtcNow,
            IsActive = true
        };

        var created = await userManager.CreateAsync(user, password);
        if (!created.Succeeded)
        {
            throw new InvalidOperationException(
                $"Demo seed could not create {email}: " +
                string.Join("; ", created.Errors.Select(error => error.Description)));
        }

        var roleResult = await userManager.AddToRoleAsync(user, role);
        if (!roleResult.Succeeded)
        {
            throw new InvalidOperationException(
                $"Demo seed could not give {email} the {role} role: " +
                string.Join("; ", roleResult.Errors.Select(error => error.Description)));
        }

        return user;
    }

    /// <summary>Same SHA-256 hex hashing OrderService uses for real order tokens.</summary>
    private static string HashToken(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
