namespace FastBip.Models;

/// <summary>
/// A browser/phone push endpoint. Either a signed-in staff device (UserId) or a
/// customer device that scanned an order QR code (OrderId) — never both.
/// </summary>
public class PushSubscription
{
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>Set for staff devices.</summary>
    public string? UserId { get; set; }

    public AppUser? User { get; set; }

    /// <summary>Set for customer devices; deleted with the order.</summary>
    public Guid? OrderId { get; set; }

    public Order? Order { get; set; }

    public string Endpoint { get; set; } = string.Empty;

    public string P256dh { get; set; } = string.Empty;

    public string Auth { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>Last time the push service accepted a notification for this device.</summary>
    public DateTime? LastSuccessAt { get; set; }

    /// <summary>Last delivery error, so the UI can explain why a device is silent.</summary>
    public string? LastError { get; set; }

    public int FailedCount { get; set; }
}
