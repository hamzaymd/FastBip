using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace FastBip.Data;

/// <summary>
/// Migration tooling (dotnet ef) builds the model through this factory instead of
/// starting the API, so generating a migration never connects to a real database.
/// The connection string is only used to pick the PostgreSQL provider.
/// </summary>
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<ApplicationDbContext>
{
    public ApplicationDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql("Host=localhost;Database=FastBip;Username=fastbip;Password=fastbip")
            .Options;

        return new ApplicationDbContext(options);
    }
}
