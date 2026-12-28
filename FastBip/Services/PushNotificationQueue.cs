using System.Text.Json;
using FastBip.Data;
using FastBip.Models;
using FastBip.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace FastBip.Services;

/// <summary>
/// Durable outbox for store notifications. Order requests only insert a row, so
/// they never wait on FCM/APNs; this worker delivers it, retries transient
/// failures with backoff, and keeps the job across restarts.
/// </summary>
public class PushNotificationQueue : BackgroundService, IPushNotificationQueue
{
    private const int BatchSize = 20;
    private const int MaxAttempts = 5;

    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(2);

    /// <summary>
    /// Gap between repeats of an alert the customer has not acknowledged. Kept
    /// short so an unacknowledged "order ready" behaves like an alarm; the whole
    /// sequence still ends the moment the customer taps it (see /ack).
    /// </summary>
    private static readonly TimeSpan AlertInterval = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan PurgeInterval = TimeSpan.FromHours(1);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<PushNotificationQueue> _logger;
    private readonly SemaphoreSlim _signal = new(0, int.MaxValue);

    private DateTime _nextPurgeAt = DateTime.UtcNow;

    public PushNotificationQueue(
        IServiceScopeFactory scopeFactory,
        ILogger<PushNotificationQueue> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    public Task EnqueueAsync(Guid storeId, PushPayload payload) =>
        QueueAsync(storeId, null, payload);

    public Task EnqueueOrderAsync(
        Guid orderId,
        PushPayload payload,
        int alerts = 1,
        TimeSpan? delay = null,
        TimeSpan? repeatEvery = null) =>
        QueueAsync(null, orderId, payload, alerts, delay, repeatEvery);

    private async Task QueueAsync(
        Guid? storeId,
        Guid? orderId,
        PushPayload payload,
        int alerts = 1,
        TimeSpan? delay = null,
        TimeSpan? repeatEvery = null)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var now = DateTime.UtcNow;

            context.PushOutbox.Add(new PushOutboxItem
            {
                StoreId = storeId,
                OrderId = orderId,
                Title = payload.Title,
                Body = payload.Body,
                Translations = payload.Translations is { Count: > 0 }
                    ? JsonSerializer.Serialize(payload.Translations)
                    : null,
                Url = payload.Url,
                Tag = payload.Tag,
                RemainingAlerts = Math.Max(0, alerts - 1),
                RepeatIntervalSeconds = Math.Max(
                    1,
                    (int)Math.Round((repeatEvery ?? AlertInterval).TotalSeconds)),
                CreatedAt = now,
                NextAttemptAt = now.Add(delay ?? TimeSpan.Zero)
            });

            await context.SaveChangesAsync();

            if (_signal.CurrentCount == 0)
                _signal.Release();
        }
        catch (Exception exception)
        {
            // Queuing is best effort: the order action already succeeded.
            _logger.LogWarning(
                exception,
                "Could not queue the push notification for store {StoreId} / order {OrderId}.",
                storeId,
                orderId);
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var hadWork = await ProcessDueAsync(stoppingToken);

                if (!hadWork)
                {
                    await PurgeIfDueAsync(stoppingToken);
                    await _signal.WaitAsync(PollInterval, stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, "Push outbox worker failed; retrying shortly.");

                try
                {
                    await Task.Delay(PollInterval, stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }
    }

    // Internal rather than private so a test can run one delivery pass without
    // waiting on the background loop.
    internal async Task<bool> ProcessDueAsync(CancellationToken stoppingToken)
    {
        using var scope = _scopeFactory.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var push = scope.ServiceProvider.GetRequiredService<IPushNotificationService>();

        var now = DateTime.UtcNow;

        var due = await context.PushOutbox
            .Where(item => item.CompletedAt == null && item.NextAttemptAt <= now)
            .OrderBy(item => item.CreatedAt)
            .Take(BatchSize)
            .ToListAsync(stoppingToken);

        if (due.Count == 0)
            return false;

        // Claim the batch so a second instance cannot send the same job twice.
        var ids = due.Select(item => item.Id).ToList();
        var claimUntil = now.AddMinutes(2);

        await context.PushOutbox
            .Where(item => ids.Contains(item.Id))
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(item => item.NextAttemptAt, claimUntil),
                stoppingToken);

        foreach (var item in due)
        {
            var translations = string.IsNullOrWhiteSpace(item.Translations)
                ? null
                : JsonSerializer.Deserialize<Dictionary<string, PushText>>(item.Translations);
            var payload = new PushPayload(
                item.Title,
                item.Body,
                item.Url,
                item.Tag,
                translations);

            var result = item.OrderId is Guid orderId
                ? await push.NotifyOrderAsync(orderId, payload)
                : item.StoreId is Guid storeId
                    ? await push.NotifyStoreAsync(storeId, payload)
                    : PushDeliveryResult.Nothing;

            if (result.Sent > 0 && item.RemainingAlerts > 0)
            {
                // Nobody opened the order yet: alert again shortly. Repeats are not
                // failures, so the attempt counter and backoff stay untouched.
                item.RemainingAlerts--;
                item.Attempts = 0;
                item.LastError = null;
                item.NextAttemptAt = DateTime.UtcNow.Add(RepeatInterval(item));
            }
            else if (result.Sent > 0 || result.Failed == 0)
            {
                item.CompletedAt = DateTime.UtcNow;
                item.LastError = null;
            }
            else if (result.Retryable && item.Attempts + 1 < MaxAttempts)
            {
                item.Attempts++;
                item.NextAttemptAt = DateTime.UtcNow.Add(Backoff(item.Attempts));
                item.LastError = $"Attempt {item.Attempts} failed: {result.Failed} device(s) rejected.";
            }
            else
            {
                item.CompletedAt = DateTime.UtcNow;
                item.LastError = $"Gave up after {item.Attempts + 1} attempt(s).";
            }
        }

        await context.SaveChangesAsync(stoppingToken);

        // A full batch means more work is probably waiting.
        return due.Count == BatchSize;
    }

    private async Task PurgeIfDueAsync(CancellationToken stoppingToken)
    {
        if (DateTime.UtcNow < _nextPurgeAt)
            return;

        _nextPurgeAt = DateTime.UtcNow.Add(PurgeInterval);

        using var scope = _scopeFactory.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        // Completed jobs are only kept long enough to inspect them.
        await context.PushOutbox
            .Where(item => item.CompletedAt != null
                && item.CompletedAt < DateTime.UtcNow.AddDays(-1))
            .ExecuteDeleteAsync(stoppingToken);
    }

    private static TimeSpan RepeatInterval(PushOutboxItem item) =>
        item.RepeatIntervalSeconds > 0
            ? TimeSpan.FromSeconds(item.RepeatIntervalSeconds)
            : AlertInterval;

    private static TimeSpan Backoff(int attempts) =>
        TimeSpan.FromSeconds(attempts switch
        {
            1 => 10,
            2 => 30,
            3 => 120,
            _ => 600
        });
}
