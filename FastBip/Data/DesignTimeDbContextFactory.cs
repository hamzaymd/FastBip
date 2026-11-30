using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace FastBip.Data;

/// <summary>
/// Migration tooling (dotnet ef) builds the model through this factory instead of
/// starting the API, so generating a migration never connects to a real database.
/// The connection string is only used to pick the SQL Server provider.
/// </summary>
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<ApplicationDbContext>
{
    public ApplicationDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer("Server=localhost;Database=FastBip;Trusted_Connection=True;")
            .Options;

        return new ApplicationDbContext(options);
    }
}
