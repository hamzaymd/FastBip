
using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using FastBip.Data;
using FastBip.DTOs.Push;
using FastBip.Services.Interfaces;
using FastBip.Services.WebPush;
using Microsoft.EntityFrameworkCore;
using PushSubscriptionEntity = FastBip.Models.PushSubscription;

namespace FastBip.Services;

/// <summary>
/// Stores browser push subscriptions and delivers Web Push notifications with
/// VAPID. Works with Chrome/Edge/Firefox on Android and with iOS 16.4+ once the
/// app is installed on the home screen.
/// </summary>
public class PushNotificationService : IPushNotificationService, IDisposable
{
    /// <summary>
    /// A device is removed after this many failed deliveries in a row that span
    /// at least <see cref="MinFailureSpan"/>. Success resets the streak. Expired
    /// subscriptions (404/410) go at once.
    /// </summary>
    public const int MaxConsecutiveFailures = 8;

    /// <summary>Guards against emptying the device list during a provider outage.</summary>
    public static readonly TimeSpan MinFailureSpan = TimeSpan.FromHours(6);

    /// <summary>One client for every send: it owns a pooled connection pool.</summary>
    private static readonly HttpClient HttpClient = new(
        new HttpClientHandler
        {
            AllowAutoRedirect = false
        })
    {
        Timeout = TimeSpan.FromSeconds(10)
    };

    private readonly ApplicationDbContext _context;
    private readonly IConfiguration _configuration;
    private readonly ILogger<PushNotificationService> _logger;
    private readonly string _privateKey;
    private readonly string _subject;
    private readonly WebPushSender? _sender;

    public PushNotificationService(
        ApplicationDbContext context,
        IConfiguration configuration,
        ILogger<PushNotificationService> logger)
    {
        _context = context;
        _configuration = configuration;
        _logger = logger;

        PublicKey = configuration["WebPush:PublicKey"] ?? string.Empty;
        _privateKey = configuration["WebPush:PrivateKey"] ?? string.Empty;

        // Apple rejects a VAPID subject whose domain does not resolve.
        var subject = configuration["WebPush:Subject"];

        if (!IsUsableSubject(subject))
        {
            if (!string.IsNullOrWhiteSpace(subject))
            {
                logger.LogWarning(
                    "WebPush:Subject \"{Subject}\" is not a valid contact (Apple requires a real https URL or mailto domain); falling back to the frontend origin.",
                    subject);
            }

            subject = configuration["Frontend:BaseUrl"]?.TrimEnd('/');
        }

        _subject = subject ?? string.Empty;

        if (string.IsNullOrWhiteSpace(_subject))
        {
            logger.LogError(
                "WebPush:Subject and Frontend:BaseUrl are both unusable; push notifications are disabled.");
        }
        else if (!string.IsNullOrWhiteSpace(PublicKey) &&
            !string.IsNullOrWhiteSpace(_privateKey))
        {
            try
            {
                _sender = new WebPushSender(
                    HttpClient,
                    PublicKey,
                    _privateKey,
                    _subject);
            }
            catch (Exception exception) when (
                exception is ArgumentException or CryptographicException)
            {
                logger.LogError(
                    exception,
                    "The configured WebPush key pair is unusable; push notifications are disabled.");
            }
        }

        IsConfigured = _sender is not null;
    }

    public void Dispose()
    {
        _sender?.Dispose();
    }

    public bool IsConfigured { get; }

    public string PublicKey { get; }

    /// <summary>
    /// Reject invalid subscriptions before they can enter the database.
    /// </summary>
    private static string NormalizeDeviceName(string? name) =>
        string.IsNullOrWhiteSpace(name) ? string.Empty : name.Trim();

    private static void ValidateSubscription(PushSubscriptionDTO dto)
    {
        if (dto is null ||
            dto.Keys is null ||
            !WebPushSender.IsValidSubscription(
                dto.Endpoint,
                dto.Keys.P256dh,
                dto.Keys.Auth))
        {
            throw new ArgumentException(
                "The push subscription endpoint or encryption keys are invalid.",
                nameof(dto));
        }
    }

    public async Task SubscribeAsync(
        string userId,
        PushSubscriptionDTO dto)
    {
        ValidateSubscription(dto);

        var existing = await _context.PushSubscriptions
            .FirstOrDefaultAsync(subscription =>
                subscription.Endpoint == dto.Endpoint);

        if (existing is null)
        {
            _context.PushSubscriptions.Add(new PushSubscriptionEntity
            {
                UserId = userId,
                Endpoint = dto.Endpoint,
                P256dh = dto.Keys.P256dh,
                Auth = dto.Keys.Auth,
                Language = PushLanguages.Normalize(dto.Language),
                DeviceName = NormalizeDeviceName(dto.DeviceName),
                CreatedAt = DateTime.UtcNow
            });
        }
        else
        {
            // The same device can sign in with another account: move the endpoint.
            // Clearing OrderId also stops it receiving notifications for an
            // order it followed as a signed-out customer earlier.
            existing.UserId = userId;
            existing.OrderId = null;
            existing.P256dh = dto.Keys.P256dh;
            existing.Auth = dto.Keys.Auth;
            existing.Language = PushLanguages.Normalize(dto.Language);
            if (!string.IsNullOrWhiteSpace(dto.DeviceName))
                existing.DeviceName = NormalizeDeviceName(dto.DeviceName);
            existing.LastError = null;
            existing.FailedCount = 0;
            existing.FailingSince = null;
        }

        await _context.SaveChangesAsync();
    }

    public async Task UnsubscribeAsync(string userId, string endpoint)
    {
        await _context.PushSubscriptions
            .Where(subscription =>
                subscription.UserId == userId &&
                subscription.Endpoint == endpoint)
            .ExecuteDeleteAsync();
    }

    public async Task UpdateLanguageAsync(string endpoint, string? language)
    {
        if (string.IsNullOrWhiteSpace(endpoint))
            return;

        var code = PushLanguages.Normalize(language);

        await _context.PushSubscriptions
            .Where(subscription => subscription.Endpoint == endpoint)
            .ExecuteUpdateAsync(setters =>
                setters.SetProperty(subscription => subscription.Language, code));
    }

    public async Task<int> SendToUserAsync(
        string userId,
        PushPayload payload)
    {
        if (!IsConfigured)
            return 0;

        var subscriptions = await _context.PushSubscriptions
            .Where(subscription => subscription.UserId == userId)
            .ToListAsync();

        var result = await SendAsync(subscriptions, payload);

        return result.Sent;
    }

    public async Task<PushDeliveryResult> NotifyStoreAsync(
        Guid storeId,
        PushPayload payload)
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

        // Owners and administrators of the organization only. Staff (Employee)
        // accounts send the order updates, so their devices get no alerts.
        var subscriptions = await _context.PushSubscriptions
            .Where(subscription =>
                subscription.UserId != null &&
                _context.Users.Any(user =>
                    user.Id == subscription.UserId &&
                    user.TenantId == tenantId &&
                    _context.UserRoles.Any(userRole =>
                        userRole.UserId == user.Id &&
                        _context.Roles.Any(role =>
                            role.Id == userRole.RoleId &&
                            (role.Name == "Admin" || role.Name == "Client")))))
            .ToListAsync();

        return await SendAsync(subscriptions, payload);
    }

    public async Task SubscribeOrderAsync(
        Guid orderId,
        PushSubscriptionDTO dto)
    {
        ValidateSubscription(dto);

        var existing = await _context.PushSubscriptions
            .FirstOrDefaultAsync(subscription =>
                subscription.Endpoint == dto.Endpoint);

        if (existing is null)
        {
            _context.PushSubscriptions.Add(new PushSubscriptionEntity
            {
                OrderId = orderId,
                Endpoint = dto.Endpoint,
                P256dh = dto.Keys.P256dh,
                Auth = dto.Keys.Auth,
                Language = PushLanguages.Normalize(dto.Language),
                DeviceName = NormalizeDeviceName(dto.DeviceName),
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
            existing.Language = PushLanguages.Normalize(dto.Language);
            if (!string.IsNullOrWhiteSpace(dto.DeviceName))
                existing.DeviceName = NormalizeDeviceName(dto.DeviceName);
            existing.LastError = null;
            existing.FailedCount = 0;
            existing.FailingSince = null;
        }

        await _context.SaveChangesAsync();
    }

    public Task UnsubscribeOrderAsync(Guid orderId, string endpoint) =>
        _context.PushSubscriptions
            .Where(subscription =>
                subscription.OrderId == orderId &&
                subscription.Endpoint == endpoint)
            .ExecuteDeleteAsync();

    public async Task<PushDeliveryResult> NotifyOrderAsync(
        Guid orderId,
        PushPayload payload)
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
        var own = await _context.PushSubscriptions
            .AsNoTracking()
            .Where(subscription => subscription.UserId == userId)
            .Select(subscription => new
            {
                subscription.LastSuccessAt,
                subscription.LastError,
                subscription.FailedCount
            })
            .ToListAsync();

        var tenantId = await _context.Users
            .AsNoTracking()
            .Where(user => user.Id == userId)
            .Select(user => user.TenantId)
            .FirstOrDefaultAsync();

        // Staff devices that receive alerts for the same workspace: the caller's
        // own devices plus colleagues in the tenant / assigned to its stores.
        var workspace = await _context.PushSubscriptions
            .AsNoTracking()
            .Where(subscription => subscription.UserId != null &&
                (subscription.UserId == userId ||
                 (tenantId != null &&
                  (_context.Users.Any(user =>
                       user.Id == subscription.UserId && user.TenantId == tenantId)
                   || _context.RestaurantEmployees.Any(employee =>
                       employee.UserId == subscription.UserId &&
                       _context.Stores.Any(store =>
                           store.Id == employee.RestaurantId &&
                           store.TenantId == tenantId))))))
            .OrderByDescending(subscription => subscription.FailedCount)
            .ThenByDescending(subscription => subscription.CreatedAt)
            .Select(subscription => new
            {
                subscription.Id,
                subscription.DeviceName,
                subscription.Language,
                subscription.LastSuccessAt,
                subscription.LastError,
                subscription.FailedCount,
                subscription.CreatedAt,
                Own = subscription.UserId == userId
            })
            .ToListAsync();

        var storeIds = tenantId is null
            ? new List<Guid>()
            : await _context.Stores
                .AsNoTracking()
                .Where(store => store.TenantId == tenantId.Value)
                .Select(store => store.Id)
                .ToListAsync();

        // Alerts still failing (retrying) or given up on in the last 24 hours.
        var failures = storeIds.Count == 0
            ? new List<PushFailureDTO>()
            : await _context.PushOutbox
                .AsNoTracking()
                .Where(item => item.LastError != null
                    && item.LastError != "Customer opened the order."
                    && item.CreatedAt > DateTime.UtcNow.AddHours(-24)
                    && ((item.StoreId != null && storeIds.Contains(item.StoreId.Value))
                        || (item.OrderId != null && _context.Orders.Any(order =>
                            order.Id == item.OrderId && storeIds.Contains(order.StoreId)))))
                .OrderByDescending(item => item.CreatedAt)
                .Take(10)
                .Select(item => new PushFailureDTO
                {
                    Title = item.Title,
                    Error = item.LastError,
                    At = item.CreatedAt,
                    CompletedAt = item.CompletedAt
                })
                .ToListAsync();

        return new PushStatusDTO
        {
            Devices = own.Count,
            LastSuccessAt = own.Max(device => device.LastSuccessAt),
            LastError = own
                .Where(device => device.LastError != null)
                .OrderByDescending(device => device.FailedCount)
                .Select(device => device.LastError)
                .FirstOrDefault(),
            DeviceList = workspace
                .Select(device => new PushDeviceStatusDTO
                {
                    Id = device.Id,
                    Label = device.DeviceName,
                    Language = device.Language,
                    LastSuccessAt = device.LastSuccessAt,
                    LastError = device.LastError,
                    FailedCount = device.FailedCount,
                    Failing = device.FailedCount > 0 && device.LastError != null,
                    ThisAccount = device.Own,
                    CreatedAt = device.CreatedAt
                })
                .ToList(),
            FailingDevices = workspace.Count(device =>
                device.FailedCount > 0 && device.LastError != null),
            RemoveAfterFailures = MaxConsecutiveFailures,
            RecentFailures = failures
        };
    }

    private async Task<PushDeliveryResult> SendAsync(
        List<PushSubscriptionEntity> subscriptions,
        PushPayload payload)
    {
        if (subscriptions.Count == 0)
            return PushDeliveryResult.Nothing;

        var sent = 0;
        var failed = 0;
        var removed = 0;
        var retryable = false;
        string? lastError = null;

        foreach (var subscription in subscriptions)
        {
            // Each device gets the alert in the language saved for it.
            var language = PushLanguages.Normalize(subscription.Language);
            var text = payload.For(language);
            var icon = await ResolveTenantLogoUrlAsync(subscription);

            var json = JsonSerializer.Serialize(new
            {
                title = text.Title,
                body = text.Body,
                url = payload.Url,
                tag = payload.Tag,
                // A staff reminder must be a new notification every time; an
                // order number, deadline, or route is added to the tag so the
                // browser cannot replace the previous alert.
                sentAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                lang = language,
                dir = language == PushLanguages.Arabic ? "rtl" : "ltr",
                icon
            });

            var result = await _sender!.SendAsync(
                subscription.Endpoint,
                subscription.P256dh,
                subscription.Auth,
                json);

            if (result.Success)
            {
                sent++;
                await MarkDeliveredAsync(subscription.Id);
            }
            else if (result.SubscriptionGone)
            {
                // The browser dropped this subscription; stop storing it.
                removed++;

                await _context.PushSubscriptions
                    .Where(row => row.Id == subscription.Id)
                    .ExecuteDeleteAsync();
            }
            else
            {
                failed++;
                retryable |= result.Transient;
                lastError = result.Error;

                var failures = subscription.FailedCount + 1;
                var failingSince = subscription.FailingSince ?? DateTime.UtcNow;

                // A single failing device must never break the order flow.
                _logger.LogWarning(
                    "Push notification failed for {EndpointHost} ({Failures} in a row): {Error}",
                    EndpointHost(subscription.Endpoint),
                    failures,
                    result.Error);

                await MarkFailedAsync(
                    subscription.Id,
                    result.Error ?? "Unknown push error",
                    failingSince);

                if (CountsTowardRemoval(result)
                    && failures >= MaxConsecutiveFailures
                    && failingSince <= DateTime.UtcNow - MinFailureSpan)
                {
                    // The device keeps failing: drop it so future alerts do not
                    // fail silently for it. The alert itself is done, not retried.
                    await _context.PushSubscriptions
                        .Where(row => row.Id == subscription.Id)
                        .ExecuteDeleteAsync();

                    removed++;
                    failed--;

                    _logger.LogWarning(
                        "Removed push device {EndpointHost} after {Failures} failed deliveries in a row.",
                        EndpointHost(subscription.Endpoint),
                        failures);
                }
            }
        }

        if (sent == 0 && failed > 0 && lastError is not null)
        {
            _logger.LogWarning(
                "No device accepted \"{Title}\": {Error}",
                payload.Title,
                lastError);
        }

        return new PushDeliveryResult(
            sent,
            failed,
            removed,
            retryable);
    }

    /// <summary>
    /// A rejected request (bad payload or server credentials) would hit every
    /// device, so it must not count toward removing a device during a
    /// configuration mistake.
    /// </summary>
    private static bool CountsTowardRemoval(WebPushSendResult result) =>
        result.Status is not (HttpStatusCode.BadRequest
            or HttpStatusCode.Unauthorized
            or HttpStatusCode.Forbidden
            or HttpStatusCode.RequestEntityTooLarge);

    /// <summary>
    /// Absolute URL of the workspace logo for the notification icon, or null to
    /// keep the FastBip icon. The device belongs to an order or to a user.
    /// </summary>
    private async Task<string?> ResolveTenantLogoUrlAsync(PushSubscriptionEntity subscription)
    {
        Guid? tenantId;

        if (subscription.OrderId is Guid orderId)
        {
            tenantId = await _context.Orders
                .AsNoTracking()
                .Where(order => order.Id == orderId)
                .Select(order => order.Store != null ? (Guid?)order.Store.TenantId : null)
                .FirstOrDefaultAsync();
        }
        else if (subscription.UserId is not null)
        {
            tenantId = await _context.Users
                .AsNoTracking()
                .Where(user => user.Id == subscription.UserId)
                .Select(user => user.TenantId)
                .FirstOrDefaultAsync();
        }
        else
        {
            return null;
        }

        if (tenantId is null)
            return null;

        var tenant = await _context.Tenants
            .AsNoTracking()
            .Where(t => t.Id == tenantId)
            .Select(t => new { t.Id, HasLogo = t.Logo != null, t.LogoUpdatedAt })
            .FirstOrDefaultAsync();

        var logoPath = tenant is null
            ? null
            : TenantBrandingUrls.Logo(tenant.Id, tenant.HasLogo, tenant.LogoUpdatedAt);

        var baseUrl = _configuration["Frontend:BaseUrl"]?.TrimEnd('/');

        if (string.IsNullOrWhiteSpace(baseUrl) || string.IsNullOrWhiteSpace(logoPath))
            return null;

        return $"{baseUrl}{logoPath}";
    }

    private static string EndpointHost(string endpoint) =>
        Uri.TryCreate(endpoint, UriKind.Absolute, out var uri)
            ? uri.Host
            : "invalid";

    private Task MarkDeliveredAsync(Guid id) =>
        _context.PushSubscriptions
            .Where(row => row.Id == id)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(row => row.LastSuccessAt, DateTime.UtcNow)
                .SetProperty(row => row.LastError, (string?)null)
                .SetProperty(row => row.FailedCount, 0)
                .SetProperty(row => row.FailingSince, (DateTime?)null));

    private Task MarkFailedAsync(Guid id, string error, DateTime failingSince) =>
        _context.PushSubscriptions
            .Where(row => row.Id == id)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(row => row.LastError, error)
                .SetProperty(
                    row => row.FailedCount,
                    row => row.FailedCount + 1)
                .SetProperty(row => row.FailingSince, failingSince));

    /// <summary>
    /// RFC 8292 allows an HTTPS URL or mailto address as the "sub" claim.
    /// Apple also requires the domain to exist.
    /// </summary>
    private static bool IsUsableSubject(string? subject)
    {
        if (string.IsNullOrWhiteSpace(subject))
            return false;

        var value = subject.Trim();

        if (value.StartsWith(
            "https://",
            StringComparison.OrdinalIgnoreCase))
        {
            return Uri.TryCreate(value, UriKind.Absolute, out var uri)
                && uri.Host.Contains('.');
        }

        if (value.StartsWith(
            "mailto:",
            StringComparison.OrdinalIgnoreCase))
        {
            var address = value["mailto:".Length..];
            var at = address.IndexOf('@');

            if (at <= 0 || at == address.Length - 1)
                return false;

            var domain = address[(at + 1)..];

            return domain.Contains('.')
                && !domain.EndsWith(
                    ".local",
                    StringComparison.OrdinalIgnoreCase)
                && !domain.EndsWith(
                    "localhost",
                    StringComparison.OrdinalIgnoreCase);
        }

        return false;
    }
}
