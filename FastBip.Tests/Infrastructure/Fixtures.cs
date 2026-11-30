using FastBip.Data;
using FastBip.Models;
using FastBip.Services;
using FastBip.Services.Interfaces;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace FastBip.Tests.Infrastructure;

public static class TestConfiguration
{
    /// <summary>
    /// The minimum configuration the services read. Values point at a frontend
    /// that does not exist: tests only compare the URLs that get built.
    /// </summary>
    public static IConfiguration Create() =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Frontend:BaseUrl"] = "https://frontend.test/",
                ["Orders:RetentionHours"] = "24"
            })
            .Build();
}

/// <summary>
/// Wires <see cref="OrderService"/> the way the app does: a scoped EF context and
/// Identity, so role lookups would work. The tests pass <c>isAdmin: true</c>,
/// which short-circuits the user lookup, so no user has to exist.
/// </summary>
public sealed class OrderServiceFixture : IDisposable
{
    private readonly ServiceProvider _provider;
    private readonly IServiceScope _scope;

    public OrderServiceFixture()
    {
        Database = new SqliteTestDatabase();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(TestConfiguration.Create());
        services.AddDbContext<ApplicationDbContext>(options => options.UseSqlite(Database.Connection));
        services
            .AddIdentityCore<AppUser>()
            .AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<ApplicationDbContext>();

        _provider = services.BuildServiceProvider();
        _scope = _provider.CreateScope();

        Context = _scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Queue = new RecordingPushQueue();

        Service = new OrderService(
            Context,
            _scope.ServiceProvider.GetRequiredService<IConfiguration>(),
            _scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>(),
            Queue);
    }

    public SqliteTestDatabase Database { get; }

    public ApplicationDbContext Context { get; }

    public RecordingPushQueue Queue { get; }

    public OrderService Service { get; }

    public void Dispose()
    {
        _scope.Dispose();
        _provider.Dispose();
        Database.Dispose();
    }
}

/// <summary>
/// Wires <see cref="StoreService"/> with Identity, so a test can act as the owner
/// of a workspace with a chosen plan and subscription status.
/// </summary>
public sealed class StoreServiceFixture : IDisposable
{
    private readonly ServiceProvider _provider;
    private readonly IServiceScope _scope;

    public StoreServiceFixture()
    {
        Database = new SqliteTestDatabase();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(TestConfiguration.Create());
        services.AddDbContext<ApplicationDbContext>(options => options.UseSqlite(Database.Connection));
        services
            .AddIdentityCore<AppUser>()
            .AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<ApplicationDbContext>();

        _provider = services.BuildServiceProvider();
        _scope = _provider.CreateScope();

        Context = _scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        UserManager = _scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        Service = new StoreService(Context, UserManager);
    }

    public SqliteTestDatabase Database { get; }

    public ApplicationDbContext Context { get; }

    public UserManager<AppUser> UserManager { get; }

    public StoreService Service { get; }

    /// <summary>A workspace on the given plan, with its owner account attached.</summary>
    public async Task<(Tenant Tenant, string UserId)> SeedWorkspaceAsync(
        TenantPlan plan,
        SubscriptionStatus status)
    {
        var tenant = new Tenant
        {
            Id = Guid.NewGuid(),
            Name = $"Tenant-{Guid.NewGuid():N}",
            Plan = plan,
            Status = status,
            CreatedAt = DateTime.UtcNow,
            TrialEndsAt = status == SubscriptionStatus.Trialing
                ? DateTime.UtcNow.AddDays(14)
                : null
        };

        Context.Tenants.Add(tenant);

        var user = new AppUser
        {
            Id = Guid.NewGuid().ToString(),
            UserName = $"owner{Guid.NewGuid():N}",
            Email = $"owner{Guid.NewGuid():N}@example.test",
            FirstName = "Test",
            LastName = "Owner",
            TenantId = tenant.Id,
            EmailConfirmed = true
        };

        var created = await UserManager.CreateAsync(user);
        if (!created.Succeeded)
        {
            throw new InvalidOperationException(
                string.Join(" ", created.Errors.Select(error => error.Description)));
        }

        return (tenant, user.Id);
    }

    public void Dispose()
    {
        _scope.Dispose();
        _provider.Dispose();
        Database.Dispose();
    }
}

/// <summary>
/// Wires the outbox worker without its background loop. The test calls
/// <c>ProcessDueAsync</c> itself, so timings are asserted instead of waited on.
/// </summary>
public sealed class QueueFixture : IDisposable
{
    private readonly ServiceProvider _provider;

    public QueueFixture()
    {
        Database = new SqliteTestDatabase();
        Push = new FakePushNotificationService();

        var services = new ServiceCollection();
        services.AddLogging();
        // A fresh context per scope over the same in-memory connection, mirroring
        // the scoped contexts the worker resolves in production.
        services.AddScoped(_ => Database.CreateContext());
        services.AddSingleton<IPushNotificationService>(Push);

        _provider = services.BuildServiceProvider();

        Queue = new PushNotificationQueue(
            _provider.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<PushNotificationQueue>.Instance);
    }

    public SqliteTestDatabase Database { get; }

    public FakePushNotificationService Push { get; }

    public PushNotificationQueue Queue { get; }

    public ApplicationDbContext CreateContext() => Database.CreateContext();

    public void Dispose()
    {
        _provider.Dispose();
        Database.Dispose();
    }
}
