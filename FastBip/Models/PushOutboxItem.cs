namespace FastBip.Models;

/// <summary>
/// A notification waiting for delivery. Persisted so a restart, crash or push
/// provider outage cannot lose it; the worker retries with backoff.
/// Exactly one target is set: a store (staff) or an order (customer device).
/// </summary>
public class PushOutboxItem
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid? StoreId { get; set; }

    public Guid? OrderId { get; set; }

    public string Title { get; set; } = string.Empty;

    public string Body { get; set; } = string.Empty;

    /// <summary>
    /// JSON of the translated title/body pairs keyed by language code. Null on
    /// rows queued before translations existed; those send Title and Body as-is.
    /// </summary>
    public string? Translations { get; set; }

    public string Url { get; set; } = string.Empty;

    public string Tag { get; set; } = string.Empty;

    public int Attempts { get; set; }

    /// <summary>
    /// Further alerts still to send while the customer has not opened the order.
    /// iOS/Android ignore a repeat vibration pattern, so insistence is achieved by
    /// delivering the notification again a few times.
    /// </summary>
    public int RemainingAlerts { get; set; }

    /// <summary>Seconds between two repeats of this alert (10 for the alarm burst).</summary>
    public int RepeatIntervalSeconds { get; set; } = 10;

    /// <summary>Set when the customer opened the order page; pending repeats stop.</summary>
    public DateTime? AcknowledgedAt { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime NextAttemptAt { get; set; } = DateTime.UtcNow;

    public DateTime? CompletedAt { get; set; }

    public string? LastError { get; set; }
}
