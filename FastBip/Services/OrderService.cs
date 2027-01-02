using System.Security.Cryptography;
using System.Text;
using FastBip.Data;
using FastBip.DTOs.Order;
using FastBip.DTOs.Tenant;
using FastBip.Errors;
using FastBip.Models;
using FastBip.Services.Interfaces;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace FastBip.Services;

public class OrderService : IOrderService
{
    private const int MinOrderNumber = OrderLookup.MinOrderNumber;
    private const int MaxOrderNumber = OrderLookup.MaxOrderNumber;

    /// <summary>Upper bound of ids accepted by one bulk "mark ready" call.</summary>
    private const int MaxBulkReady = 30;

    /// <summary>Gap between two customer reminders after the first "ready" alert.</summary>
    public static readonly TimeSpan CustomerReminderInterval = TimeSpan.FromSeconds(15);

    /// <summary>Number of reminders: 120 × 15 s ≈ 30 minutes of coverage.</summary>
    public const int CustomerReminderAlerts = 120;

    private readonly ApplicationDbContext _context;
    private readonly IConfiguration _configuration;
    private readonly UserManager<AppUser> _userManager;
    private readonly IPushNotificationQueue _notifications;
    private readonly IStoreEventBus? _storeEvents;

    public OrderService(
        ApplicationDbContext context,
        IConfiguration configuration,
        UserManager<AppUser> userManager,
        IPushNotificationQueue notifications,
        IStoreEventBus? storeEvents = null)
    {
        _context = context;
        _configuration = configuration;
        _userManager = userManager;
        _notifications = notifications;
        _storeEvents = storeEvents;
    }

    public async Task<OrderResponseDTO> CreateOrderAsync(
        CreateOrderDTO dto,
        string userId,
        bool isAdmin)
    {
        if (!TryNormalizeOrderNumber(dto.OrderNumber, out var orderNumber))
        {
            throw new BadRequestException(
                $"Order number must be a whole number between {MinOrderNumber} and {MaxOrderNumber}.");
        }

        var store = await FindAccessibleStoreAsync(dto.StoreId, userId, isAdmin)
            ?? throw new NotFoundException("Store not found.");

        // A suspended workspace keeps its data but stops taking new orders.
        var tenant = await _context.Tenants
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.Id == store.TenantId);

        if (tenant is not null && !TenantLimits.IsWritable(tenant.Status))
        {
            throw new BadRequestException(
                "This workspace is suspended. Restore the subscription to take new orders.");
        }

        // An employee may only use their own block (21–50, 51–80, ...).
        var allowedRanges = await GetAllowedRangesAsync(store, userId, isAdmin);

        if (!allowedRanges.Any(range =>
                orderNumber >= range.Start && orderNumber <= range.End))
        {
            throw new BadRequestException(allowedRanges.Count == 1
                ? $"Order number must be between {allowedRanges[0].Start} and {allowedRanges[0].End}."
                : "Order number is not in an active staff range for this store.");
        }

        var number = orderNumber.ToString();

        if (await IsNumberInUseAsync(store.Id, number))
        {
            throw new BadRequestException(
                $"Order number {number} is already in use at this store.");
        }

        // Generate a cryptographically secure token.
        var token = OrderLookup.GenerateSecureToken();

        // Store only its hash in the database.
        var tokenHash = HashToken(token);

        // Validate the frontend URL before persisting so a misconfiguration cannot
        // leave an order row behind while the request fails with a 500.
        var frontendUrl = _configuration["Frontend:BaseUrl"];

        if (string.IsNullOrWhiteSpace(frontendUrl))
        {
            throw new InvalidOperationException(
                "Frontend:BaseUrl is not configured.");
        }

        // The customer link lives as long as the order row: the retention job
        // deletes orders after Orders:RetentionHours, so line the two up.
        var linkLifetimeHours = _configuration.GetValue(
            "Orders:RetentionHours",
            OrderRetentionService.DefaultRetentionHours);

        if (linkLifetimeHours <= 0)
            linkLifetimeHours = OrderRetentionService.DefaultRetentionHours;

        var now = DateTime.UtcNow;

        // Who is accountable for this order: the signed-in owner or employee.
        var takenBy = await _userManager.FindByIdAsync(userId);

        var order = new Models.Order
        {
            Id = Guid.NewGuid(),
            StoreId = store.Id,
            OrderNumber = number,
            // A new order goes straight to the kitchen: Preparing ("En préparation").
            Status = OrderStatus.Preparing,
            CustomerTokenHash = tokenHash,
            CustomerToken = token,
            CreatedAt = now,
            ExpiresAt = now.AddHours(linkLifetimeHours),
            TakenByUserId = takenBy?.Id,
            TakenByName = DisplayName(takenBy)
        };

        _context.Orders.Add(order);

        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            // Two staff can tap the same free number at once; the loser gets a
            // conflict instead of a 500.
            throw new ConflictException("That order number was just taken. Pick another one.");
        }

        // Other staff open on this store see the number taken right away.
        NotifyStoreOrdersChanged(store.Id, order);

        // Persisted to the outbox: the customer URL comes back without waiting on FCM/APNs.
        var label = OrderLabel(order.OrderNumber);

        await _notifications.EnqueueAsync(store.Id, LocalizedPayload(
            $"New order {label}",
            $"{store.Name} — order {label} was just created.",
            "/orders",
            $"order-created-{order.Id}",
            $"Nouvelle commande {label}",
            $"{store.Name} — la commande {label} vient d’être créée.",
            $"طلب جديد {label}",
            $"{store.Name} — تم إنشاء الطلب {label} للتو."));

        var customerUrl =
            $"{frontendUrl.TrimEnd('/')}/order/{token}";

        return new OrderResponseDTO
        {
            Id = order.Id,
            StoreId = order.StoreId,
            OrderNumber = order.OrderNumber,
            Status = order.Status.ToString(),
            CustomerUrl = customerUrl,
            CreatedAt = order.CreatedAt,
            ExpiresAt = order.ExpiresAt,
            TakenByUserId = order.TakenByUserId,
            TakenByName = order.TakenByName
        };
    }

    public async Task<PublicOrderResponseDTO?> GetOrderByTokenAsync(
        string token)
    {
        if (string.IsNullOrWhiteSpace(token))
            return null;

        var tokenHash = HashToken(token);

        var order = await _context.Orders
            .AsNoTracking()
            .Include(o => o.Store)
            .FirstOrDefaultAsync(o =>
                o.CustomerTokenHash == tokenHash);

        if (order == null || order.ExpiresAt <= DateTime.UtcNow)
            return null;

        return await ToPublicResponseAsync(order);
    }

    public async Task<PublicOrderResponseDTO?> GetLatestOrderAsync(
        Guid storeId,
        string orderNumber,
        string? orderKey = null)
    {
        var normalized = OrderLookup.NormalizeOrderNumber(orderNumber);

        if (normalized is null)
            return null;

        var now = DateTime.UtcNow;

        // Only live orders: a completed or cancelled number can be reused later,
        // and an old row of that number must not answer for the new order.
        var order = await _context.Orders
            .AsNoTracking()
            .Include(o => o.Store)
            .Where(o => o.StoreId == storeId
                && o.OrderNumber == normalized
                && o.ExpiresAt > now
                && (o.Status == OrderStatus.Pending
                    || o.Status == OrderStatus.Preparing
                    || o.Status == OrderStatus.Ready))
            .OrderByDescending(o => o.CreatedAt)
            .FirstOrDefaultAsync();

        if (order is null)
            return null;

        // A number can be reused after a cancel or a pickup. A page that already
        // follows one order sends its key back, so it can never slide onto the
        // next order that gets the same number.
        var publicKey = OrderLookup.PublicKey(order.Id, order.CustomerToken);

        if (!string.IsNullOrWhiteSpace(orderKey)
            && !string.Equals(publicKey, orderKey.Trim(), StringComparison.Ordinal))
            return null;

        var branding = order.Store is null
            ? new TenantBrandingDTO()
            : await GetTenantBrandingAsync(order.Store.TenantId);

        // The public page acknowledges with this derived key. It never exposes
        // the full order token, so the staff view stays private.
        return new PublicOrderResponseDTO
        {
            OrderId = order.Id,
            StoreName = order.Store?.Name ?? string.Empty,
            TenantId = branding.TenantId,
            TenantName = branding.TenantName,
            TenantLogoUrl = branding.LogoUrl,
            WebsiteUrl = branding.WebsiteUrl,
            InstagramUrl = branding.InstagramUrl,
            OrderNumber = normalized,
            Status = order.Status.ToString(),
            CreatedAt = order.CreatedAt,
            ExpiresAt = order.ExpiresAt,
            OrderKey = publicKey
        };
    }

    private async Task<PublicOrderResponseDTO> ToPublicResponseAsync(Models.Order order)
    {
        var branding = order.Store is null
            ? new TenantBrandingDTO()
            : await GetTenantBrandingAsync(order.Store.TenantId);

        return new PublicOrderResponseDTO
        {
            OrderId = order.Id,
            StoreName = order.Store?.Name ?? string.Empty,
            TenantId = branding.TenantId,
            TenantName = branding.TenantName,
            TenantLogoUrl = branding.LogoUrl,
            WebsiteUrl = branding.WebsiteUrl,
            InstagramUrl = branding.InstagramUrl,
            OrderNumber = order.OrderNumber,
            Status = order.Status.ToString(),
            CreatedAt = order.CreatedAt,
            ExpiresAt = order.ExpiresAt
        };
    }

    private async Task<TenantBrandingDTO> GetTenantBrandingAsync(Guid tenantId)
    {
        var row = await _context.Tenants
            .AsNoTracking()
            .Where(t => t.Id == tenantId)
            .Select(t => new
            {
                t.Id,
                t.Name,
                HasLogo = t.Logo != null,
                t.LogoUpdatedAt,
                t.WebsiteUrl,
                t.InstagramUrl
            })
            .FirstOrDefaultAsync();

        return row is null
            ? new TenantBrandingDTO()
            : new TenantBrandingDTO
            {
                TenantId = row.Id,
                TenantName = row.Name,
                LogoUrl = TenantBrandingUrls.Logo(row.Id, row.HasLogo, row.LogoUpdatedAt),
                WebsiteUrl = row.WebsiteUrl,
                InstagramUrl = row.InstagramUrl
            };
    }

    public async Task<List<PublicStoreOrderDTO>> GetPublicStoreOrdersAsync(Guid storeId)
    {
        var now = DateTime.UtcNow;

        var orders = await _context.Orders
            .AsNoTracking()
            .Where(o => o.StoreId == storeId
                && o.ExpiresAt > now
                && (o.Status == OrderStatus.Pending
                    || o.Status == OrderStatus.Preparing
                    || o.Status == OrderStatus.Ready))
            .OrderBy(o => o.CreatedAt)
            .Select(o => new { o.Id, o.OrderNumber, o.Status })
            .ToListAsync();

        return orders
            .Select(o => new PublicStoreOrderDTO
            {
                OrderId = o.Id,
                OrderNumber = o.OrderNumber,
                Status = o.Status.ToString()
            })
            .ToList();
    }

    public async Task<bool> AcknowledgeOrderNumberAsync(
        Guid storeId,
        string orderNumber,
        string? orderKey)
    {
        var normalized = OrderLookup.NormalizeOrderNumber(orderNumber);

        if (normalized is null || string.IsNullOrWhiteSpace(orderKey))
            return false;

        var now = DateTime.UtcNow;

        var order = await _context.Orders
            .AsNoTracking()
            .Where(o => o.StoreId == storeId
                && o.OrderNumber == normalized
                && o.ExpiresAt > now
                && o.Status == OrderStatus.Ready)
            .OrderByDescending(o => o.CreatedAt)
            .Select(o => new { o.Id, o.CustomerToken })
            .FirstOrDefaultAsync();

        if (order is null || string.IsNullOrWhiteSpace(order.CustomerToken))
            return false;

        // Without this check anyone who guessed a number could stop the
        // customer's alerts. The key comes only from the public lookup answer.
        if (!string.Equals(
                OrderLookup.PublicKey(order.Id, order.CustomerToken),
                orderKey.Trim(),
                StringComparison.Ordinal))
            return false;

        await AcknowledgeOrderPushAsync(order.Id);

        return true;
    }

    public async Task<Guid?> GetActiveOrderIdByNumberAsync(
        Guid storeId,
        string orderNumber,
        string? orderKey)
    {
        var normalized = OrderLookup.NormalizeOrderNumber(orderNumber);

        if (normalized is null || string.IsNullOrWhiteSpace(orderKey))
            return null;

        var now = DateTime.UtcNow;

        var order = await _context.Orders
            .AsNoTracking()
            .Where(o => o.StoreId == storeId
                && o.OrderNumber == normalized
                && o.ExpiresAt > now
                && (o.Status == OrderStatus.Pending
                    || o.Status == OrderStatus.Preparing
                    || o.Status == OrderStatus.Ready))
            .OrderByDescending(o => o.CreatedAt)
            .Select(o => new { o.Id, o.CustomerToken })
            .FirstOrDefaultAsync();

        if (order is null || string.IsNullOrWhiteSpace(order.CustomerToken))
            return null;

        // Same derived key the page uses to acknowledge: a guessed number alone
        // cannot register a device for another customer's order.
        if (!string.Equals(
                OrderLookup.PublicKey(order.Id, order.CustomerToken),
                orderKey.Trim(),
                StringComparison.Ordinal))
            return null;

        return order.Id;
    }

    public async Task<Guid?> GetActiveOrderIdAsync(string token)
    {
        if (string.IsNullOrWhiteSpace(token))
            return null;

        var tokenHash = HashToken(token);

        return await _context.Orders
            .AsNoTracking()
            .Where(order => order.CustomerTokenHash == tokenHash
                && order.ExpiresAt > DateTime.UtcNow)
            .Select(order => (Guid?)order.Id)
            .FirstOrDefaultAsync();
    }

    public async Task<OrderNumberAvailabilityDTO> GetAvailableNumbersAsync(
        Guid storeId,
        string userId,
        bool isAdmin)
    {
        var store = await FindAccessibleStoreAsync(storeId, userId, isAdmin)
            ?? throw new NotFoundException("Store not found.");

        var ranges = await GetAllowedRangesAsync(store, userId, isAdmin);

        var usedNumbers = await _context.Orders
            .AsNoTracking()
            .Where(o => o.StoreId == store.Id
                && o.ExpiresAt > DateTime.UtcNow
                && (o.Status == OrderStatus.Pending
                    || o.Status == OrderStatus.Preparing
                    || o.Status == OrderStatus.Ready))
            .Select(o => o.OrderNumber)
            .ToListAsync();

        var used = usedNumbers
            .Select(value => int.TryParse(value, out var parsed) ? parsed : 0)
            .ToHashSet();

        var available = ranges
            .SelectMany(range => Enumerable.Range(range.Start, range.End - range.Start + 1))
            .Where(number => !used.Contains(number))
            .Distinct()
            .OrderBy(number => number)
            .ToList();

        return new OrderNumberAvailabilityDTO
        {
            Ranges = ranges,
            Available = available
        };
    }

    public async Task<List<OrderListItemDTO>> GetOrdersAsync(
        Guid storeId,
        string userId,
        bool isAdmin)
    {
        var store = await FindAccessibleStoreAsync(storeId, userId, isAdmin)
            ?? throw new NotFoundException("Store not found.");

        var orders = await _context.Orders
            .AsNoTracking()
            .Where(o => o.StoreId == store.Id)
            .OrderByDescending(o => o.CreatedAt)
            .Take(100)
            .ToListAsync();

        var frontendUrl = GetFrontendBaseUrl();

        return orders
            .Select(order => MapListItem(order, store.Name, frontendUrl))
            .ToList();
    }

    public async Task<OrderListItemDTO?> ChangeStatusAsync(
        Guid orderId,
        OrderStatus target,
        string userId,
        bool isAdmin)
    {
        var order = await _context.Orders
            .AsNoTracking()
            .Include(o => o.Store)
            .FirstOrDefaultAsync(o => o.Id == orderId);

        if (order?.Store is null)
            return null;

        if (!await CanAccessStoreAsync(order.Store, userId, isAdmin))
            return null;

        if (!IsTransitionAllowed(order.Status, target))
        {
            throw new ConflictException(
                $"Order {OrderLabel(order.OrderNumber)} is {order.Status} and cannot be marked {target}.");
        }

        // Two employees can tap at the same time. Only the request that moves
        // the row out of its current status wins; the other gets a conflict and
        // queues no notification, so the customer is not alerted twice.
        var currentStatus = order.Status;
        var now = DateTime.UtcNow;

        var updated = await _context.Orders
            .Where(o => o.Id == orderId && o.Status == currentStatus)
            .ExecuteUpdateAsync(setters =>
            {
                setters.SetProperty(o => o.Status, target);

                if (target == OrderStatus.Ready)
                    setters.SetProperty(o => o.ReadyAt, now);
            });

        if (updated == 0)
        {
            throw new ConflictException(
                $"Order {OrderLabel(order.OrderNumber)} was just updated by someone else. Refresh and try again.");
        }

        order.Status = target;

        if (target == OrderStatus.Ready)
            order.ReadyAt = now;

        // The kitchen, the order board and the customer board update together.
        NotifyStoreOrdersChanged(order.StoreId, order);

        if (target is OrderStatus.Completed or OrderStatus.Cancelled)
        {
            // The order is picked up or dropped: the customer no longer needs
            // the "ready" alerts or their reminder.
            await StopOrderAlertsAsync(
                order.Id,
                target == OrderStatus.Completed
                    ? "Order was collected."
                    : "Order was cancelled.");
        }

        if (target == OrderStatus.Ready)
        {
            var readyLabel = OrderLabel(order.OrderNumber);

            await _notifications.EnqueueAsync(order.StoreId, LocalizedPayload(
                $"Order {readyLabel} is ready",
                $"{order.Store.Name} — order {readyLabel} is ready for pickup.",
                "/orders",
                $"order-{order.Id}",
                $"Commande {readyLabel} prête",
                $"{order.Store.Name} — la commande {readyLabel} est prête à retirer.",
                $"الطلب {readyLabel} جاهز",
                $"{order.Store.Name} — الطلب {readyLabel} جاهز للاستلام."));

            // The customer who scanned the QR code, with no account involved.
            if (!string.IsNullOrWhiteSpace(order.CustomerToken))
            {
                // First alert, right away: the order is ready.
                await _notifications.EnqueueOrderAsync(order.Id, LocalizedPayload(
                    $"Order {readyLabel} is ready",
                    $"Your order at {order.Store.Name} is ready for pickup.",
                    $"/order/{order.CustomerToken}",
                    $"order-ready-{order.Id}",
                    $"Commande {readyLabel} prête",
                    $"Votre commande chez {order.Store.Name} est prête à retirer.",
                    $"الطلب {readyLabel} جاهز",
                    $"طلبك في {order.Store.Name} جاهز للاستلام."));

                // Reminders every 15 s, for about 30 minutes, so a closed phone
                // keeps ringing like an alarm until the customer opens the
                // order, collects it or it is cancelled.
                await _notifications.EnqueueOrderAsync(order.Id, LocalizedPayload(
                    $"Reminder: order {readyLabel} is ready",
                    $"Your order at {order.Store.Name} is still waiting for pickup.",
                    $"/order/{order.CustomerToken}",
                    $"order-reminder-{order.Id}",
                    $"Rappel : commande {readyLabel} prête",
                    $"Votre commande chez {order.Store.Name} vous attend toujours.",
                    $"تذكير: الطلب {readyLabel} جاهز",
                    $"طلبك في {order.Store.Name} ما زال بانتظار الاستلام."),
                    alerts: CustomerReminderAlerts,
                    delay: CustomerReminderInterval,
                    repeatEvery: CustomerReminderInterval);
            }
        }

        return MapListItem(order, order.Store.Name, GetFrontendBaseUrl());
    }

    /// <summary>
    /// Marks several orders Ready in one call. Each order is handled on its own:
    /// a bad or already-ready order is reported in its line and never stops the
    /// others. Every order that becomes Ready still queues its own alerts.
    /// </summary>
    public async Task<List<MarkReadyResultDTO>> MarkReadyBulkAsync(
        List<Guid> orderIds,
        string userId,
        bool isAdmin)
    {
        var ids = (orderIds ?? []).Distinct().ToList();

        if (ids.Count == 0)
            throw new BadRequestException("Select at least one order.");

        if (ids.Count > MaxBulkReady)
            throw new BadRequestException($"Select at most {MaxBulkReady} orders at a time.");

        var results = new List<MarkReadyResultDTO>(ids.Count);

        foreach (var orderId in ids)
        {
            try
            {
                var order = await ChangeStatusAsync(orderId, OrderStatus.Ready, userId, isAdmin);

                results.Add(new MarkReadyResultDTO
                {
                    OrderId = orderId,
                    Ok = order is not null,
                    Order = order,
                    Error = order is null ? "Order not found." : null
                });
            }
            catch (ApiException exception)
            {
                // ConflictException (already ready, cancelled) and any other
                // rule failure stay on this line; the next order still runs.
                results.Add(new MarkReadyResultDTO
                {
                    OrderId = orderId,
                    Ok = false,
                    Error = exception.Message
                });
            }
        }

        return results;
    }

    public async Task<OrderReminderResultDTO?> SendReminderAsync(
        Guid orderId,
        string userId,
        bool isAdmin)
    {
        var order = await _context.Orders
            .Include(o => o.Store)
            .FirstOrDefaultAsync(o => o.Id == orderId);

        if (order?.Store is null)
            return null;

        if (!await CanAccessStoreAsync(order.Store, userId, isAdmin))
            return null;

        if (order.Status != OrderStatus.Ready)
            throw new ConflictException("Only a ready order can get a reminder.");

        if (order.ExpiresAt <= DateTime.UtcNow)
            throw new ConflictException("This order has expired.");

        if (string.IsNullOrWhiteSpace(order.CustomerToken))
            return new OrderReminderResultDTO();

        // One device row follows one order; a customer can open the order on
        // several devices, and each of them gets the reminder.
        var devices = await _context.PushSubscriptions
            .AsNoTracking()
            .CountAsync(subscription => subscription.OrderId == order.Id);

        if (devices == 0)
            return new OrderReminderResultDTO();

        // Each staff tap is one new alert. The tag is unique per tap so the
        // browser shows a new notification and the open page rings again.
        var reminderId = Guid.NewGuid();

        var reminderLabel = OrderLabel(order.OrderNumber);

        await _notifications.EnqueueOrderAsync(order.Id, LocalizedPayload(
            $"Reminder: order {reminderLabel} is ready",
            $"Your order at {order.Store.Name} is still waiting for pickup.",
            $"/order/{order.CustomerToken}",
            $"order-manual-reminder-{order.Id}-{reminderId}",
            $"Rappel : commande {reminderLabel} prête",
            $"Votre commande chez {order.Store.Name} vous attend toujours.",
            $"تذكير: الطلب {reminderLabel} جاهز",
            $"طلبك في {order.Store.Name} ما زال بانتظار الاستلام."),
            alerts: 1);

        return new OrderReminderResultDTO { Devices = devices };
    }

    /// <summary>Customer opened the tracking page: drop the remaining repeats.</summary>
    public Task AcknowledgeOrderPushAsync(Guid orderId) =>
        _context.PushOutbox
            .Where(item => item.OrderId == orderId && item.CompletedAt == null)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(item => item.CompletedAt, DateTime.UtcNow)
                .SetProperty(item => item.AcknowledgedAt, DateTime.UtcNow)
                .SetProperty(item => item.LastError, "Customer opened the order."));

    /// <summary>The order is finished or cancelled: drop its pending alerts.</summary>
    private Task StopOrderAlertsAsync(Guid orderId, string reason) =>
        _context.PushOutbox
            .Where(item => item.OrderId == orderId && item.CompletedAt == null)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(item => item.CompletedAt, DateTime.UtcNow)
                .SetProperty(item => item.LastError, reason));

    // ── Helpers ─────────────────────────────────────────────────────

    private void NotifyStoreOrdersChanged(Guid storeId, Models.Order order) =>
        _storeEvents?.Publish(
            storeId,
            new StoreEvent(StoreEventKinds.OrdersChanged, order.OrderNumber, order.Status.ToString()));

    /// <summary>English text plus French and Arabic for each device language.</summary>
    private static PushPayload LocalizedPayload(
        string title,
        string body,
        string url,
        string tag,
        string titleFr,
        string bodyFr,
        string titleAr,
        string bodyAr) =>
        new(title, body, url, tag, new Dictionary<string, PushText>
        {
            [PushLanguages.French] = new(titleFr, bodyFr),
            [PushLanguages.Arabic] = new(titleAr, bodyAr)
        });

    private static bool IsTransitionAllowed(OrderStatus current, OrderStatus target) =>
        target switch
        {
            OrderStatus.Preparing => current == OrderStatus.Pending,
            OrderStatus.Ready => current is OrderStatus.Pending or OrderStatus.Preparing,
            OrderStatus.Completed => current == OrderStatus.Ready,
            OrderStatus.Cancelled => current is OrderStatus.Pending or OrderStatus.Preparing,
            _ => false
        };

    private static bool TryNormalizeOrderNumber(string? value, out int number)
    {
        if (!int.TryParse(value?.Trim(), out number))
            return false;

        // Reject "0105", "+105", " 105 " variants so one number has one
        // representation. New orders use the employee number blocks (21+).
        return number >= MinOrderNumber
            && number <= MaxOrderNumber
            && number.ToString() == value?.Trim();
    }

    /// <summary>
    /// Numbers the caller may take at this store. Staff get their own block;
    /// owners and administrators get every staff block, or the first block
    /// when the store has no employees yet.
    /// </summary>
    private async Task<List<OrderNumberRangeDTO>> GetAllowedRangesAsync(
        Store store,
        string userId,
        bool isAdmin)
    {
        if (!isAdmin)
        {
            var user = await _userManager.FindByIdAsync(userId);

            if (user is not null && await IsEmployeeOnlyAsync(user))
            {
                var link = await _context.RestaurantEmployees
                    .FirstOrDefaultAsync(e => e.UserId == userId && e.RestaurantId == store.Id);

                if (link is null)
                    return new List<OrderNumberRangeDTO>();

                if (link.OrderRangeStart <= 0)
                {
                    var usedStarts = await _context.RestaurantEmployees
                        .AsNoTracking()
                        .Where(e => e.RestaurantId == store.Id && e.UserId != userId)
                        .Select(e => e.OrderRangeStart)
                        .ToListAsync();

                    var assigned = OrderRanges.NextFreeStart(usedStarts);

                    if (assigned is null)
                        return new List<OrderNumberRangeDTO>();

                    link.OrderRangeStart = assigned.Value;
                    await _context.SaveChangesAsync();
                }

                return new List<OrderNumberRangeDTO>
                {
                    ToRange(link.OrderRangeStart)
                };
            }
        }

        var starts = await _context.RestaurantEmployees
            .AsNoTracking()
            .Where(e => e.RestaurantId == store.Id && e.OrderRangeStart > 0)
            .Select(e => e.OrderRangeStart)
            .Distinct()
            .OrderBy(start => start)
            .ToListAsync();

        if (starts.Count == 0)
            starts.Add(OrderRanges.FirstStart);

        return starts.Select(ToRange).ToList();
    }

    private static OrderNumberRangeDTO ToRange(int start) => new()
    {
        Start = start,
        End = OrderRanges.EndFor(start)
    };

    private async Task<bool> IsNumberInUseAsync(Guid storeId, string number)
    {
        var activeNumbers = await _context.Orders
            .AsNoTracking()
            .Where(o => o.StoreId == storeId
                && o.ExpiresAt > DateTime.UtcNow
                && (o.Status == OrderStatus.Pending
                    || o.Status == OrderStatus.Preparing
                    || o.Status == OrderStatus.Ready))
            .Select(o => o.OrderNumber)
            .ToListAsync();

        return activeNumbers.Contains(number);
    }

    private async Task<Store?> FindAccessibleStoreAsync(
        Guid storeId,
        string userId,
        bool isAdmin)
    {
        var store = await _context.Stores
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == storeId);

        if (store is null)
            return null;

        return await CanAccessStoreAsync(store, userId, isAdmin) ? store : null;
    }

    private async Task<bool> CanAccessStoreAsync(
        Store store,
        string userId,
        bool isAdmin)
    {
        if (isAdmin)
            return true;

        var user = await _userManager.FindByIdAsync(userId);

        if (user is null || user.TenantId != store.TenantId)
            return false;

        // Employees only work in stores they are explicitly assigned to;
        // the Client (boss) covers every store of their organization.
        if (await IsEmployeeOnlyAsync(user))
        {
            return await _context.RestaurantEmployees
                .AnyAsync(e => e.UserId == userId && e.RestaurantId == store.Id);
        }

        return true;
    }

    private async Task<bool> IsEmployeeOnlyAsync(AppUser user)
    {
        var roles = await _userManager.GetRolesAsync(user);

        return roles.Contains("Employee")
            && !roles.Contains("Client")
            && !roles.Contains("Admin");
    }

    private string GetFrontendBaseUrl() =>
        _configuration["Frontend:BaseUrl"]?.TrimEnd('/') ?? string.Empty;

    private static OrderListItemDTO MapListItem(
        Models.Order order,
        string storeName,
        string frontendUrl) =>
        new()
        {
            Id = order.Id,
            StoreId = order.StoreId,
            StoreName = storeName,
            OrderNumber = order.OrderNumber,
            Status = order.Status.ToString(),
            CreatedAt = order.CreatedAt,
            ReadyAt = order.ReadyAt,
            CustomerUrl = BuildCustomerUrl(frontendUrl, order.CustomerToken),
            TakenByUserId = order.TakenByUserId,
            TakenByName = order.TakenByName
        };

    /// <summary>Order number shown on tickets, screens and alerts (plain digits).</summary>
    public static string OrderLabel(string? orderNumber) =>
        (orderNumber ?? string.Empty).Trim();

    /// <summary>"First Last" when the profile has it, otherwise the username.</summary>
    private static string? DisplayName(AppUser? user)
    {
        if (user is null)
            return null;

        var name = $"{user.FirstName} {user.LastName}".Trim();

        return string.IsNullOrEmpty(name) ? user.UserName : name;
    }

    private static string BuildCustomerUrl(string frontendUrl, string token) =>
        string.IsNullOrWhiteSpace(frontendUrl) || string.IsNullOrWhiteSpace(token)
            ? string.Empty
            : $"{frontendUrl}/order/{token}";

    private static string HashToken(string token)
    {
        var bytes = Encoding.UTF8.GetBytes(token);
        var hash = SHA256.HashData(bytes);

        return Convert.ToHexString(hash);
    }
}
