using FastBip.Data;
using FastBip.DTOs.Dashboard;
using FastBip.DTOs.Order;
using FastBip.Models;
using FastBip.Services.Interfaces;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace FastBip.Services;

/// <summary>
/// Aggregates the order board into the numbers the dashboard shows. Kept in one
/// place so "open", "ready" and the averages mean exactly the same thing on
/// every screen.
/// </summary>
public class DashboardService : IDashboardService
{
    private const int WindowHours = 24;
    private const int HourBuckets = 12;
    private const int ActiveOrderLimit = 8;

    private static readonly OrderStatus[] QueueStatuses =
    [
        OrderStatus.Pending,
        OrderStatus.Preparing,
        OrderStatus.Ready
    ];

    /// <summary>Workflow order for the legend (the enum values are not sequential).</summary>
    private static readonly OrderStatus[] StatusOrder =
    [
        OrderStatus.Pending,
        OrderStatus.Preparing,
        OrderStatus.Ready,
        OrderStatus.Completed,
        OrderStatus.Cancelled
    ];

    private readonly ApplicationDbContext _context;
    private readonly UserManager<AppUser> _userManager;
    private readonly IConfiguration _configuration;

    public DashboardService(
        ApplicationDbContext context,
        UserManager<AppUser> userManager,
        IConfiguration configuration)
    {
        _context = context;
        _userManager = userManager;
        _configuration = configuration;
    }

    public async Task<DashboardSummaryDTO> GetSummaryAsync(string userId, bool isAdmin)
    {
        var now = DateTime.UtcNow;

        var (storeIds, stores, scope, isEmployeeOnly) =
            await ResolveScopeAsync(userId, isAdmin);

        var summary = new DashboardSummaryDTO
        {
            Scope = scope,
            WindowHours = WindowHours,
            GeneratedAt = now
        };

        if (storeIds.Count == 0)
        {
            summary.ByStatus = EmptyStatusSlices();
            summary.ByHour = EmptyHourBuckets(now);
            return summary;
        }

        var since = now.AddHours(-WindowHours);

        // Orders are deleted after 24h, so this window is the whole history while
        // the queue stays readable for anything still open.
        var orders = await _context.Orders
            .AsNoTracking()
            .Where(order => storeIds.Contains(order.StoreId)
                && (order.CreatedAt >= since || QueueStatuses.Contains(order.Status)))
            .ToListAsync();

        var storeNames = stores.ToDictionary(store => store.Id, store => store.Name);

        summary.OrdersInWindow = orders.Count;
        summary.OpenNow = orders.Count(order =>
            order.Status is OrderStatus.Pending or OrderStatus.Preparing);
        summary.ReadyNow = orders.Count(order => order.Status == OrderStatus.Ready);
        summary.CompletedInWindow = orders.Count(order => order.Status == OrderStatus.Completed);
        summary.CancelledInWindow = orders.Count(order => order.Status == OrderStatus.Cancelled);

        summary.AveragePrepMinutes = AveragePrepMinutes(orders);

        var openOrders = orders
            .Where(order => order.Status is OrderStatus.Pending or OrderStatus.Preparing)
            .ToList();

        if (openOrders.Count > 0)
        {
            summary.AverageWaitMinutes = openOrders.Average(order =>
                Math.Max(0, (now - order.CreatedAt).TotalMinutes));

            var oldest = openOrders.MinBy(order => order.CreatedAt)!;
            summary.OldestOpenMinutes = (int)Math.Max(0, (now - oldest.CreatedAt).TotalMinutes);
            summary.OldestOpenOrderNumber = oldest.OrderNumber;
        }

        summary.ByStatus = StatusOrder
            .Select(status => new DashboardStatusSliceDTO
            {
                Status = status.ToString(),
                Count = orders.Count(order => order.Status == status)
            })
            .ToList();

        summary.ByHour = BuildHourBuckets(orders, now);

        summary.ActiveOrders = orders
            .Where(order => QueueStatuses.Contains(order.Status))
            .OrderBy(order => order.CreatedAt)
            .Take(ActiveOrderLimit)
            .Select(order => MapListItem(
                order,
                storeNames.GetValueOrDefault(order.StoreId, string.Empty)))
            .ToList();

        var staffByStore = await _context.RestaurantEmployees
            .AsNoTracking()
            .Where(employee => storeIds.Contains(employee.RestaurantId))
            .GroupBy(employee => employee.RestaurantId)
            .Select(group => new { StoreId = group.Key, Count = group.Select(e => e.UserId).Distinct().Count() })
            .ToListAsync();

        var staffLookup = staffByStore.ToDictionary(row => row.StoreId, row => row.Count);

        summary.AssignedStaff = staffByStore.Sum(row => row.Count);

        summary.Stores = stores
            .Select(store =>
            {
                var storeOrders = orders.Where(order => order.StoreId == store.Id).ToList();

                return new DashboardStoreSummaryDTO
                {
                    StoreId = store.Id,
                    Name = store.Name,
                    Open = storeOrders.Count(order =>
                        order.Status is OrderStatus.Pending or OrderStatus.Preparing),
                    Ready = storeOrders.Count(order => order.Status == OrderStatus.Ready),
                    Completed = storeOrders.Count(order => order.Status == OrderStatus.Completed),
                    Cancelled = storeOrders.Count(order => order.Status == OrderStatus.Cancelled),
                    OrdersInWindow = storeOrders.Count,
                    AveragePrepMinutes = AveragePrepMinutes(storeOrders),
                    AssignedStaff = staffLookup.GetValueOrDefault(store.Id)
                };
            })
            .OrderByDescending(row => row.OrdersInWindow)
            .ToList();

        // Staff headers say "My stores"; the workspace owner sees everything they own.
        if (isEmployeeOnly)
            summary.Scope = "My stores";

        return summary;
    }

    /// <summary>
    /// Same access rules as the order board: admins see every store, staff only
    /// their assignments, the owner every store in their workspace.
    /// </summary>
    private async Task<(List<Guid> StoreIds, List<Store> Stores, string Scope, bool IsEmployeeOnly)>
        ResolveScopeAsync(string userId, bool isAdmin)
    {
        IQueryable<Store> query = _context.Stores.AsNoTracking();

        var isEmployeeOnly = false;

        if (!isAdmin)
        {
            var user = await _userManager.FindByIdAsync(userId);

            if (user?.TenantId is null)
                return ([], [], "Workspace", false);

            query = query.Where(store => store.TenantId == user.TenantId);

            var roles = await _userManager.GetRolesAsync(user);
            isEmployeeOnly = roles.Contains("Employee")
                && !roles.Contains("Client")
                && !roles.Contains("Admin");

            if (isEmployeeOnly)
            {
                query = query.Where(store => _context.RestaurantEmployees
                    .Any(employee => employee.UserId == userId && employee.RestaurantId == store.Id));
            }
        }

        var stores = await query
            .Select(store => new Store { Id = store.Id, Name = store.Name })
            .ToListAsync();

        var scope = isEmployeeOnly ? "My stores" : "Workspace";

        return (stores.Select(store => store.Id).ToList(), stores, scope, isEmployeeOnly);
    }

    private static double? AveragePrepMinutes(IReadOnlyCollection<Order> orders)
    {
        var prepared = orders
            .Where(order => order.ReadyAt is not null)
            .Select(order => Math.Max(0, (order.ReadyAt!.Value - order.CreatedAt).TotalMinutes))
            .ToList();

        return prepared.Count == 0 ? null : prepared.Average();
    }

    private static List<DashboardHourBucketDTO> BuildHourBuckets(
        IEnumerable<Order> orders,
        DateTime now)
    {
        // Twelve one-hour buckets ending with the current hour, oldest first.
        var currentHour = new DateTime(now.Year, now.Month, now.Day, now.Hour, 0, 0, DateTimeKind.Utc);

        return Enumerable.Range(0, HourBuckets)
            .Select(index => currentHour.AddHours(index - (HourBuckets - 1)))
            .Select(start => new DashboardHourBucketDTO
            {
                HourStart = start,
                Label = start.ToString("HH:mm"),
                Count = orders.Count(order =>
                    order.CreatedAt >= start && order.CreatedAt < start.AddHours(1))
            })
            .ToList();
    }

    private static List<DashboardHourBucketDTO> EmptyHourBuckets(DateTime now) =>
        BuildHourBuckets([], now);

    private static List<DashboardStatusSliceDTO> EmptyStatusSlices() =>
        StatusOrder
            .Select(status => new DashboardStatusSliceDTO { Status = status.ToString(), Count = 0 })
            .ToList();

    private OrderListItemDTO MapListItem(Order order, string storeName)
    {
        var frontendUrl = _configuration["Frontend:BaseUrl"]?.TrimEnd('/') ?? string.Empty;

        return new OrderListItemDTO
        {
            Id = order.Id,
            StoreId = order.StoreId,
            StoreName = storeName,
            OrderNumber = order.OrderNumber,
            Status = order.Status.ToString(),
            CreatedAt = order.CreatedAt,
            ReadyAt = order.ReadyAt,
            TakenByUserId = order.TakenByUserId,
            TakenByName = order.TakenByName,
            CustomerUrl = string.IsNullOrWhiteSpace(frontendUrl)
                || string.IsNullOrWhiteSpace(order.CustomerToken)
                    ? string.Empty
                    : $"{frontendUrl}/order/{order.CustomerToken}"
        };
    }
}
