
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

public class PushStatusDTO
{
    /// <summary>Devices registered for the signed-in user.</summary>
    public int Devices { get; set; }

    /// <summary>Last time a push service accepted a notification for one of them.</summary>
    public DateTime? LastSuccessAt { get; set; }

    /// <summary>Latest delivery error, null when every device is healthy.</summary>
    public string? LastError { get; set; }
}

public class PushPublicKeyDTO
{
    /// <summary>VAPID public key (base64url), empty when push is not configured.</summary>
    public string PublicKey { get; set; } = string.Empty;

    public bool Enabled { get; set; }
}
