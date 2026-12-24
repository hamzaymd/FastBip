using FastBip.Services.Interfaces;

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

    /// <summary>
    /// Language this device chose when it subscribed (en, fr or ar). Alerts are
    /// composed in this language, even when other devices on the same account or
    /// order use another one.
    /// </summary>
    public string Language { get; set; } = PushLanguages.English;

    /// <summary>
    /// Friendly browser/phone name sent by the device, e.g. "Chrome · Android",
    /// so staff can tell which device is not receiving alerts.
    /// </summary>
    public string DeviceName { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>Last time the push service accepted a notification for this device.</summary>
    public DateTime? LastSuccessAt { get; set; }

    /// <summary>Last delivery error, so the UI can explain why a device is silent.</summary>
    public string? LastError { get; set; }

    public int FailedCount { get; set; }

    /// <summary>
    /// First failure of the current streak. The removal rule needs both a failure
    /// count and this time span, so a short push-provider outage cannot remove
    /// every device at once.
    /// </summary>
    public DateTime? FailingSince { get; set; }
}
