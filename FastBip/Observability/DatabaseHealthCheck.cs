using FastBip.Data;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace FastBip.Observability;

/// <summary>
/// Readiness probe: can the API actually reach its database right now?
/// Used by <c>GET /health</c>, which a load balancer or uptime monitor polls.
/// </summary>
public sealed class DatabaseHealthCheck : IHealthCheck
{
    private readonly IServiceScopeFactory _scopeFactory;

    public DatabaseHealthCheck(IServiceScopeFactory scopeFactory) => _scopeFactory = scopeFactory;

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

            return await db.Database.CanConnectAsync(cancellationToken)
                ? HealthCheckResult.Healthy("The database answered.")
                : HealthCheckResult.Unhealthy("The database did not answer.");
        }
        catch (Exception exception)
        {
            // A failing probe must report, never throw.
            return HealthCheckResult.Unhealthy("The database check failed.", exception);
        }
    }
}
