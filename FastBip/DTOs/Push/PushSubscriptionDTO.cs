
using System.ComponentModel.DataAnnotations;

namespace FastBip.DTOs.Push;

public class PushKeysDTO
{
    [Required(ErrorMessage = "p256dh is required.")]
    [StringLength(
        128,
        MinimumLength = 1,
        ErrorMessage = "p256dh has an invalid length.")]
    public string P256dh { get; set; } = string.Empty;

    [Required(ErrorMessage = "auth is required.")]
    [StringLength(
        64,
        MinimumLength = 1,
        ErrorMessage = "auth has an invalid length.")]
    public string Auth { get; set; } = string.Empty;
}

public class PushSubscriptionDTO
{
    [Required(ErrorMessage = "Endpoint is required.")]
    [StringLength(
        4096,
        MinimumLength = 1,
        ErrorMessage = "Endpoint has an invalid length.")]
    public string Endpoint { get; set; } = string.Empty;

    [Required(ErrorMessage = "Subscription keys are required.")]
    public PushKeysDTO Keys { get; set; } = new();

    /// <summary>Language for alerts sent to this device: en, fr or ar.</summary>
    [StringLength(8)]
    public string? Language { get; set; }

    /// <summary>Friendly browser/phone name shown to staff in the device list.</summary>
    [StringLength(80)]
    public string? DeviceName { get; set; }
}

public class PushLanguageDTO
{
    [Required(ErrorMessage = "Endpoint is required.")]
    [StringLength(
        4096,
        MinimumLength = 1,
        ErrorMessage = "Endpoint has an invalid length.")]
    public string Endpoint { get; set; } = string.Empty;

    /// <summary>Language for alerts sent to this device: en, fr or ar.</summary>
    [StringLength(8)]
    public string? Language { get; set; }
}

public class PushUnsubscribeDTO
{
    [Required(ErrorMessage = "Endpoint is required.")]
    [StringLength(
        4096,
        MinimumLength = 1,
        ErrorMessage = "Endpoint has an invalid length.")]
    public string Endpoint { get; set; } = string.Empty;
}

public class PushDeviceStatusDTO
{
    public Guid Id { get; set; }

    /// <summary>Device name sent at subscribe time; empty for older devices.</summary>
    public string Label { get; set; } = string.Empty;

    public string Language { get; set; } = "en";

    public DateTime? LastSuccessAt { get; set; }

    /// <summary>Last error the push service returned for this device.</summary>
    public string? LastError { get; set; }

    /// <summary>Failed deliveries in a row since the last success.</summary>
    public int FailedCount { get; set; }

    public bool Failing { get; set; }

    /// <summary>True when the device belongs to the signed-in user.</summary>
    public bool ThisAccount { get; set; }

    public DateTime CreatedAt { get; set; }
}

public class PushFailureDTO
{
    /// <summary>Alert title as queued (English); the UI translates it.</summary>
    public string Title { get; set; } = string.Empty;

    public string? Error { get; set; }

    public DateTime At { get; set; }

    /// <summary>Null while the outbox is still retrying this alert.</summary>
    public DateTime? CompletedAt { get; set; }
}

public class PushStatusDTO
{
    /// <summary>Devices registered for the signed-in user.</summary>
    public int Devices { get; set; }

    /// <summary>Last time a push service accepted a notification for one of them.</summary>
    public DateTime? LastSuccessAt { get; set; }

    /// <summary>Latest delivery error, null when every device is healthy.</summary>
    public string? LastError { get; set; }

    /// <summary>Staff devices that can receive this workspace's alerts.</summary>
    public List<PushDeviceStatusDTO> DeviceList { get; set; } = new();

    /// <summary>Devices in the workspace whose last delivery failed.</summary>
    public int FailingDevices { get; set; }

    /// <summary>Consecutive failures after which a device is removed.</summary>
    public int RemoveAfterFailures { get; set; }

    /// <summary>Alerts the server could not deliver in the last 24 hours.</summary>
    public List<PushFailureDTO> RecentFailures { get; set; } = new();
}

public class PushPublicKeyDTO
{
    /// <summary>VAPID public key (base64url), empty when push is not configured.</summary>
    public string PublicKey { get; set; } = string.Empty;

    public bool Enabled { get; set; }
}
