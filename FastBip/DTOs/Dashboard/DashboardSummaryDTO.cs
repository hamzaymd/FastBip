using FastBip.DTOs.Order;

namespace FastBip.DTOs.Dashboard;

/// <summary>
/// One screen of operational numbers for the caller's scope: their whole
/// workspace for an owner, or just the assigned stores for staff. The API does
/// the aggregation so the client never guesses a KPI from a partial list.
/// </summary>
public class DashboardSummaryDTO
{
    /// <summary>"Workspace" for owners/admins, "My stores" for staff.</summary>
    public string Scope { get; set; } = "Workspace";

    /// <summary>How far back the volume KPIs look. Orders are deleted after 24h.</summary>
    public int WindowHours { get; set; } = 24;

    public DateTime GeneratedAt { get; set; }

    // ── Headline numbers ───────────────────────────────────────────
    public int OrdersInWindow { get; set; }

    /// <summary>Pending + Preparing right now.</summary>
    public int OpenNow { get; set; }

    /// <summary>Ready and waiting to be handed over.</summary>
    public int ReadyNow { get; set; }

    public int CompletedInWindow { get; set; }

    public int CancelledInWindow { get; set; }

    /// <summary>Average minutes from creation to "ready" for orders that reached it.</summary>
    public double? AveragePrepMinutes { get; set; }

    /// <summary>Average time the orders still open have been waiting.</summary>
    public double? AverageWaitMinutes { get; set; }

    /// <summary>Longest current wait, the number that needs action first.</summary>
    public int? OldestOpenMinutes { get; set; }

    public string? OldestOpenOrderNumber { get; set; }

    /// <summary>Staff assigned to the stores in scope.</summary>
    public int AssignedStaff { get; set; }

    // ── Breakdowns ─────────────────────────────────────────────────
    public List<DashboardStatusSliceDTO> ByStatus { get; set; } = new();

    /// <summary>Order volume per hour for the last 12 hours, oldest first.</summary>
    public List<DashboardHourBucketDTO> ByHour { get; set; } = new();

    public List<DashboardStoreSummaryDTO> Stores { get; set; } = new();

    /// <summary>Orders still moving through the queue, oldest first.</summary>
    public List<OrderListItemDTO> ActiveOrders { get; set; } = new();
}

public class DashboardStatusSliceDTO
{
    /// <summary>OrderStatus name, e.g. "Pending".</summary>
    public string Status { get; set; } = string.Empty;

    public int Count { get; set; }
}

public class DashboardHourBucketDTO
{
    /// <summary>ISO start of the hour.</summary>
    public DateTime HourStart { get; set; }

    /// <summary>Short label for the axis, e.g. "14:00".</summary>
    public string Label { get; set; } = string.Empty;

    public int Count { get; set; }
}

public class DashboardStoreSummaryDTO
{
    public Guid StoreId { get; set; }

    public string Name { get; set; } = string.Empty;

    public int Open { get; set; }

    public int Ready { get; set; }

    public int Completed { get; set; }

    public int Cancelled { get; set; }

    public int OrdersInWindow { get; set; }

    public double? AveragePrepMinutes { get; set; }

    public int AssignedStaff { get; set; }
}
