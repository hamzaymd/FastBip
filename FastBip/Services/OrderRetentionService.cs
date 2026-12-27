using FastBip.Data;
using Microsoft.EntityFrameworkCore;

namespace FastBip.Services;

/// <summary>
/// Deletes orders once they are older than the retention window (24h by default)
/// so the table only holds the current day of service.
/// </summary>
public class OrderRetentionService : BackgroundService
{
    public const int DefaultRetentionHours = 24;
    public const int DefaultCleanupIntervalMinutes = 30;

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IConfiguration _configuration;
    private readonly ILogger<OrderRetentionService> _logger;

    public OrderRetentionService(
        IServiceScopeFactory scopeFactory,
        IConfiguration configuration,
        ILogger<OrderRetentionService> logger)
    {
        _scopeFactory = scopeFactory;
        _configuration = configuration;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var intervalMinutes = Math.Max(
            1,
            _configuration.GetValue(
                "Orders:CleanupIntervalMinutes",
                DefaultCleanupIntervalMinutes));

        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(intervalMinutes));

        try
        {
            // Run once at startup, then on every tick.
            do
            {
                await DeleteExpiredOrdersAsync(stoppingToken);
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Normal shutdown.
        }
    }

    // Internal so a test can run one cleanup pass without waiting on the timer.
    internal async Task DeleteExpiredOrdersAsync(CancellationToken stoppingToken)
    {
        var retentionHours = _configuration.GetValue(
            "Orders:RetentionHours",
            DefaultRetentionHours);

        // A non-positive window would wipe every order; refuse instead.
        if (retentionHours <= 0)
        {
            _logger.LogWarning(
                "Orders:RetentionHours must be greater than zero; skipping order cleanup.");
            return;
        }

        var cutoff = DateTime.UtcNow.AddHours(-retentionHours);

        try
        {
            using var scope = _scopeFactory.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

            var removed = await context.Orders
                .Where(order => order.CreatedAt < cutoff)
                .ExecuteDeleteAsync(stoppingToken);

            if (removed > 0)
            {
                _logger.LogInformation(
                    "Deleted {Count} order(s) created before {Cutoff:u}.",
                    removed,
                    cutoff);
            }

            // Expired refresh tokens can never be used again: drop them with the
            // same cleanup pass so the table does not grow without bound.
            var now = DateTime.UtcNow;
            var removedTokens = await context.RefreshTokens
                .Where(token => token.ExpiresAt < now)
                .ExecuteDeleteAsync(stoppingToken);

            if (removedTokens > 0)
            {
                _logger.LogInformation(
                    "Deleted {Count} expired refresh token(s).",
                    removedTokens);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Normal shutdown.
        }
        catch (Exception exception)
        {
            // Never let a cleanup failure stop the host.
            _logger.LogError(exception, "Order retention cleanup failed.");
        }
    }
}
