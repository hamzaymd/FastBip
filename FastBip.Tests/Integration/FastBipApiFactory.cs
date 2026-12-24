using FastBip.Data;
using FastBip.Services;
using FastBip.Services.Interfaces;
using FastBip.Tests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace FastBip.Tests.Integration;

/// <summary>
/// Runs the real API in memory for the integration tests.
/// <para>
/// Two things are replaced, everything else (routing, model binding, auth,
/// controllers, services) is the production pipeline:
/// </para>
/// <list type="bullet">
/// <item>SQL Server → open in-memory SQLite connection, so tests never touch the
/// developer database. The schema comes from <c>EnsureCreated</c> because the EF
/// migrations contain SQL Server-only SQL.</item>
/// <item>The background workers are removed, so the outbox cannot deliver or
/// complete rows while a test is asserting on them.</item>
/// </list>
/// <para>
/// The API reads its JWT settings before the host is built, so they are supplied
/// as environment variables for the test process instead of user secrets (which
/// only load in the Development environment).
/// </para>
/// </summary>
public sealed class FastBipApiFactory : WebApplicationFactory<FastBip.Program>
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");

    static FastBipApiFactory()
    {
        Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", "Test");
        Environment.SetEnvironmentVariable("Jwt__Issuer", "FastBipTests");
        Environment.SetEnvironmentVariable("Jwt__Audience", "FastBipTestsClient");
        Environment.SetEnvironmentVariable("Jwt__SecretKey", "integration-tests-only-secret-key-0123456789");
        Environment.SetEnvironmentVariable(
            "ConnectionStrings__DefaultConnection",
            "Host=localhost;Database=FastBipTests;Username=test;Password=test");
    }

    public FastBipApiFactory()
    {
        _connection.Open();

        // Services builds the host, which is when the SQLite registration below
        // takes effect. The schema then comes from the EF model.
        using var scope = Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<ApplicationDbContext>()
            .Database.EnsureCreated();

        // Program seeds these roles next to the migrations, which tests skip.
        // Registration assigns "Client", so without them signup throws.
        IdentitySeeder
            .SeedRolesAsync(scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>())
            .GetAwaiter()
            .GetResult();
    }

    /// <summary>Captures password reset emails instead of using SMTP.</summary>
    public FakeEmailService Email { get; } = new();

    public IServiceScope CreateServiceScope() => Services.CreateScope();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // Added last, so it wins over appsettings.json and user secrets: the API
        // must be deterministic no matter what the developer has configured for
        // their real devices (the tests expect push to be unconfigured).
        builder.ConfigureAppConfiguration((_, configuration) =>
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["WebPush:PublicKey"] = string.Empty,
                ["WebPush:PrivateKey"] = string.Empty,
                ["Frontend:BaseUrl"] = "https://frontend.test"
            }));

        builder.ConfigureTestServices(services =>
        {
            // The outbox worker and the order retention job would mutate the
            // tables between the arrange and assert steps of a test. The web
            // host's own IHostedService is type-registered and stays.
            var workers = services
                .Where(descriptor => descriptor.ServiceType == typeof(IHostedService)
                    && (descriptor.ImplementationType == typeof(OrderRetentionService)
                        || (descriptor.ImplementationFactory is not null
                            && descriptor.ImplementationType is null)))
                .ToList();

            foreach (var worker in workers)
                services.Remove(worker);

            // Drop every EF Sql Server registration, including the options
            // configuration, so only the SQLite provider is active.
            var dbRegistrations = services
                .Where(descriptor => descriptor.ServiceType == typeof(ApplicationDbContext)
                    || descriptor.ServiceType == typeof(DbContextOptions<ApplicationDbContext>)
                    || (descriptor.ServiceType.IsGenericType
                        && descriptor.ServiceType.GetGenericTypeDefinition().Name
                            .StartsWith("IDbContextOptionsConfiguration", StringComparison.Ordinal)))
                .ToList();

            foreach (var registration in dbRegistrations)
                services.Remove(registration);

            services.AddDbContext<ApplicationDbContext>(options => options.UseSqlite(_connection));

            services.RemoveAll<IEmailService>();
            services.AddSingleton<IEmailService>(Email);
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);

        if (disposing)
            _connection.Dispose();
    }
}
