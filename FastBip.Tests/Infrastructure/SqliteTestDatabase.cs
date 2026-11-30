using FastBip.Data;
using FastBip.Models;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace FastBip.Tests.Infrastructure;

/// <summary>
/// A throwaway relational database for one test.
/// <para>
/// The app uses SQL Server, but tests must not touch the developer's real data.
/// SQLite in-memory keeps the schema and the SQL semantics (including
/// <c>ExecuteUpdate</c>/<c>ExecuteDelete</c>, which the outbox and the customer
/// ack rely on) while disappearing when the test ends.
/// </para>
/// <para>
/// The connection is opened once and kept open: an in-memory SQLite database is
/// deleted as soon as its last connection closes.
/// </para>
/// </summary>
public sealed class SqliteTestDatabase : IDisposable
{
    private readonly SqliteConnection _connection;

    public SqliteTestDatabase()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        Options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(_connection)
            .Options;

        // EnsureCreated builds the schema from the EF model instead of running the
        // SQL Server migrations, which contain provider-specific SQL.
        using var context = CreateContext();
        context.Database.EnsureCreated();
    }

    public DbContextOptions<ApplicationDbContext> Options { get; }

    /// <summary>The live connection, so a DI container can share this database.</summary>
    public SqliteConnection Connection => _connection;

    /// <summary>A new context over the same connection, like a scoped request would get.</summary>
    public ApplicationDbContext CreateContext() => new(Options);

    public void Dispose() => _connection.Dispose();
}

/// <summary>Small builders for the rows every order test needs.</summary>
public static class TestData
{
    /// <summary>Adds a tenant with one store and returns the store.</summary>
    public static async Task<Store> SeedStoreAsync(ApplicationDbContext context)
    {
        var tenant = new Tenant
        {
            Id = Guid.NewGuid(),
            Name = $"Tenant-{Guid.NewGuid():N}"
        };

        var store = new Store
        {
            Id = Guid.NewGuid(),
            Name = $"Store-{Guid.NewGuid():N}",
            TenantId = tenant.Id
        };

        context.Tenants.Add(tenant);
        context.Stores.Add(store);
        await context.SaveChangesAsync();

        return store;
    }

    /// <summary>
    /// The SHA-256 hex hash the service stores for a QR token. Only used to build
    /// rows the API is supposed to find by token.
    /// </summary>
    public static string TokenHash(string token) =>
        Convert.ToHexString(
            System.Security.Cryptography.SHA256.HashData(
                System.Text.Encoding.UTF8.GetBytes(token)));
}
