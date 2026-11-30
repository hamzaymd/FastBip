using System.Net;
using System.Text.Json;
using FastBip.Data;
using FastBip.DTOs.Push;
using FastBip.Services.Interfaces;
using Microsoft.EntityFrameworkCore;
using WebPush;
using PushSubscriptionEntity = FastBip.Models.PushSubscription;
using WebPushSubscription = WebPush.PushSubscription;

namespace FastBip.Services;

/// <summary>
/// Stores browser push subscriptions and delivers Web Push notifications with
/// VAPID. Works with Chrome/Edge/Firefox on Android and with iOS 16.4+ once the
/// app is installed on the home screen.
/// </summary>
public class PushNotificationService : IPushNotificationService
{
    /// <summary>One client for every send: it owns a pooled HttpClient.</summary>
    private static readonly WebPushClient Client = new();

    private readonly ApplicationDbContext _context;
    private readonly ILogger<PushNotificationService> _logger;
    private readonly string _privateKey;
    private readonly string _subject;

    public PushNotificationService(
        ApplicationDbContext context,
        IConfiguration configuration,
        ILogger<PushNotificationService> logger)
    {
        _context = context;
        _logger = logger;

        PublicKey = configuration["WebPush:PublicKey"] ?? string.Empty;
        _privateKey = configuration["WebPush:PrivateKey"] ?? string.Empty;

        // Apple rejects a VAPID subject whose domain does not resolve (403
        // BadJwtToken), so a placeholder like mailto:admin@fastbip.local silently
        // breaks every iOS device while Android keeps working. The app's own
        // https origin is always a valid subject.
        var subject = configuration["WebPush:Subject"];
        if (!IsUsableSubject(subject))
        {
            logger.LogWarning(
                "WebPush:Subject \"{Subject}\" is not a valid contact (Apple requires a real https URL or mailto domain); falling back to the frontend origin.",
                subject);
            subject = configuration["Frontend:BaseUrl"]?.TrimEnd('/');
        }

        _subject = string.IsNullOrWhiteSpace(subject) ? "https://fastbip.app" : subject;

        IsConfigured = !string.IsNullOrWhiteSpace(PublicKey)
            && !string.IsNullOrWhiteSpace(_privateKey);
    }

    public bool IsConfigured { get; }

    public string PublicKey { get; }

    public async Task SubscribeAsync(string userId, PushSubscriptionDTO dto)
    {
        var existing = await _context.PushSubscriptions
            .FirstOrDefaultAsync(subscription => subscription.Endpoint == dto.Endpoint);

        if (existing is null)
        {
            _context.PushSubscriptions.Add(new PushSubscriptionEntity
            {
                UserId = userId,
                Endpoint = dto.Endpoint,
                P256dh = dto.Keys.P256dh,
                Auth = dto.Keys.Auth,
                CreatedAt = DateTime.UtcNow
            });
        }
        else
        {
            // The same device can sign in with another account: move the endpoint.
            existing.UserId = userId;
            existing.P256dh = dto.Keys.P256dh;
            existing.Auth = dto.Keys.Auth;
            existing.LastError = null;
            existing.FailedCount = 0;
        }

        await _context.SaveChangesAsync();
    }

    public async Task UnsubscribeAsync(string userId, string endpoint)
    {
        await _context.PushSubscriptions
            .Where(subscription => subscription.UserId == userId
                && subscription.Endpoint == endpoint)
            .ExecuteDeleteAsync();
    }

    public async Task<int> SendToUserAsync(string userId, PushPayload payload)
    {
        if (!IsConfigured)
            return 0;

        var subscriptions = await _context.PushSubscriptions
            .Where(subscription => subscription.UserId == userId)
            .ToListAsync();

        var result = await SendAsync(subscriptions, payload);

        return result.Sent;
    }

    public async Task<PushDeliveryResult> NotifyStoreAsync(Guid storeId, PushPayload payload)
    {
        if (!IsConfigured)
            return PushDeliveryResult.Nothing;

        var tenantId = await _context.Stores
            .AsNoTracking()
            .Where(store => store.Id == storeId)
            .Select(store => (Guid?)store.TenantId)
            .FirstOrDefaultAsync();

        if (tenantId is null)
            return PushDeliveryResult.Nothing;

        // Owners of the organization plus employees assigned to this store.
        var subscriptions = await _context.PushSubscriptions
            .Where(subscription =>
                _context.Users.Any(user =>
                    user.Id == subscription.UserId && user.TenantId == tenantId)
                || _context.RestaurantEmployees.Any(employee =>
                    employee.UserId == subscription.UserId
                    && employee.RestaurantId == storeId))
            .ToListAsync();

        return await SendAsync(subscriptions, payload);
    }

    public async Task SubscribeOrderAsync(Guid orderId, PushSubscriptionDTO dto)
    {
        var existing = await _context.PushSubscriptions
            .FirstOrDefaultAsync(subscription => subscription.Endpoint == dto.Endpoint);

        if (existing is null)
        {
            _context.PushSubscriptions.Add(new PushSubscriptionEntity
            {
                OrderId = orderId,
                Endpoint = dto.Endpoint,
                P256dh = dto.Keys.P256dh,
                Auth = dto.Keys.Auth,
                CreatedAt = DateTime.UtcNow
            });
        }
        else
        {
            // The device may have been registered for another order or by staff.
            existing.OrderId = orderId;
            existing.UserId = null;
            existing.P256dh = dto.Keys.P256dh;
            existing.Auth = dto.Keys.Auth;
            existing.LastError = null;
            existing.FailedCount = 0;
        }

        await _context.SaveChangesAsync();
    }

    public Task UnsubscribeOrderAsync(Guid orderId, string endpoint) =>
        _context.PushSubscriptions
            .Where(subscription => subscription.OrderId == orderId
                && subscription.Endpoint == endpoint)
            .ExecuteDeleteAsync();

    public async Task<PushDeliveryResult> NotifyOrderAsync(Guid orderId, PushPayload payload)
    {
        if (!IsConfigured)
            return PushDeliveryResult.Nothing;

        var subscriptions = await _context.PushSubscriptions
            .Where(subscription => subscription.OrderId == orderId)
            .ToListAsync();

        return await SendAsync(subscriptions, payload);
    }

    public async Task<PushStatusDTO> GetStatusAsync(string userId)
    {
        var devices = await _context.PushSubscriptions
            .AsNoTracking()
            .Where(subscription => subscription.UserId == userId)
            .Select(subscription => new
            {
                subscription.LastSuccessAt,
                subscription.LastError,
                subscription.FailedCount
            })
            .ToListAsync();

        return new PushStatusDTO
        {
            Devices = devices.Count,
            LastSuccessAt = devices.Max(device => device.LastSuccessAt),
            LastError = devices
                .Where(device => device.LastError != null)
                .OrderByDescending(device => device.FailedCount)
                .Select(device => device.LastError)
                .FirstOrDefault()
        };
    }

    private async Task<PushDeliveryResult> SendAsync(
        List<PushSubscriptionEntity> subscriptions,
        PushPayload payload)
    {
        if (subscriptions.Count == 0)
            return PushDeliveryResult.Nothing;

        var json = JsonSerializer.Serialize(new
        {
            title = payload.Title,
            body = payload.Body,
            url = payload.Url,
            tag = payload.Tag
        });

        var vapid = new VapidDetails(_subject, PublicKey, _privateKey);

        var sent = 0;
        var failed = 0;
        var removed = 0;
        var retryable = false;
        string? lastError = null;

        foreach (var subscription in subscriptions)
        {
            try
            {
                await Client.SendNotificationAsync(
                    new WebPushSubscription(
                        subscription.Endpoint,
                        subscription.P256dh,
                        subscription.Auth),
                    json,
                    vapid);

                sent++;
                await MarkDeliveredAsync(subscription.Id);
            }
            catch (WebPushException exception)
                when (exception.StatusCode == HttpStatusCode.NotFound
                    || exception.StatusCode == HttpStatusCode.Gone)
            {
                // The browser dropped this subscription; stop storing it.
                removed++;
                await _context.PushSubscriptions
                    .Where(row => row.Id == subscription.Id)
                    .ExecuteDeleteAsync();
            }
            catch (Exception exception)
            {
                failed++;
                retryable |= IsTransient(exception);
                lastError = Describe(exception);

                // A single failing device must never break the order flow.
                _logger.LogWarning(
                    exception,
                    "Push notification failed for {Endpoint}.",
                    subscription.Endpoint);

                await MarkFailedAsync(subscription.Id, lastError);
            }
        }

        if (sent == 0 && failed > 0 && lastError is not null)
        {
            _logger.LogWarning(
                "No device accepted \"{Title}\": {Error}",
                payload.Title,
                lastError);
        }

        return new PushDeliveryResult(sent, failed, removed, retryable);
    }

    private Task MarkDeliveredAsync(Guid id) =>
        _context.PushSubscriptions
            .Where(row => row.Id == id)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(row => row.LastSuccessAt, DateTime.UtcNow)
                .SetProperty(row => row.LastError, (string?)null)
                .SetProperty(row => row.FailedCount, 0));

    private Task MarkFailedAsync(Guid id, string error) =>
        _context.PushSubscriptions
            .Where(row => row.Id == id)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(row => row.LastError, error)
                .SetProperty(row => row.FailedCount, row => row.FailedCount + 1));

    /// <summary>429 and 5xx are worth retrying; a rejected request is not.</summary>
    private static bool IsTransient(Exception exception) =>
        exception switch
        {
            WebPushException webPush =>
                webPush.StatusCode == HttpStatusCode.TooManyRequests
                || (int)webPush.StatusCode >= 500,
            HttpRequestException => true,
            TaskCanceledException => true,
            _ => false
        };

    private static string Describe(Exception exception) =>
        exception is WebPushException webPush
            ? $"HTTP {(int)webPush.StatusCode}: {webPush.Message}"
            : exception.Message;

    /// <summary>
    /// RFC 8292 allows an https URL or a mailto address as the "sub" claim, but
    /// Apple also requires the domain to exist ("fastbip.local" and "localhost"
    /// are refused with 403 BadJwtToken).
    /// </summary>
    private static bool IsUsableSubject(string? subject)
    {
        if (string.IsNullOrWhiteSpace(subject))
            return false;

        var value = subject.Trim();

        if (value.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            return Uri.TryCreate(value, UriKind.Absolute, out var uri)
                && uri.Host.Contains('.');

        if (value.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase))
        {
            var address = value["mailto:".Length..];
            var at = address.IndexOf('@');

            if (at <= 0 || at == address.Length - 1)
                return false;

            var domain = address[(at + 1)..];

            return domain.Contains('.')
                && !domain.EndsWith(".local", StringComparison.OrdinalIgnoreCase)
                && !domain.EndsWith("localhost", StringComparison.OrdinalIgnoreCase);
        }

        return false;
    }
}
