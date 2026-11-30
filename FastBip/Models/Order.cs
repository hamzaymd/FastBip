
namespace FastBip.Models;

// Numeric values are persisted as ints: keep them stable, do not renumber.
public enum OrderStatus
{
    Pending = 0,
    Ready = 1,
    Cancelled = 2,
    Preparing = 3,
    Completed = 4
}

public class Order
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid StoreId { get; set; }

    public string OrderNumber { get; set; } = string.Empty;

    public OrderStatus Status { get; set; } = OrderStatus.Pending;

    // SHA-256 hash of the public QR token, used for customer lookups.
    public string CustomerTokenHash { get; set; } = string.Empty;

    // Raw QR token, kept so staff can re-display the QR while the order exists.
    public string CustomerToken { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>Account (owner or staff) that took the order; null on legacy rows.</summary>
    public string? TakenByUserId { get; set; }

    /// <summary>
    /// Display name at the time the order was taken. Stored alongside the id so
    /// the board still reads correctly if the account is renamed or removed.
    /// </summary>
    public string? TakenByName { get; set; }

    public DateTime? ReadyAt { get; set; }

    public DateTime ExpiresAt { get; set; }

    // Navigation property
    public Store? Store { get; set; }
}
