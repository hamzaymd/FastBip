using FastBip.DTOs.Push;

namespace FastBip.Services.Interfaces;

/// <summary>Interface languages a push device can receive alerts in.</summary>
public static class PushLanguages
{
    public const string English = "en";
    public const string French = "fr";
    public const string Arabic = "ar";

    private static readonly string[] Supported = [English, French, Arabic];

    /// <summary>Two-letter code; anything unknown becomes English.</summary>
    public static string Normalize(string? language)
    {
        var code = language?.Trim().ToLowerInvariant();
        return code is not null && Supported.Contains(code) ? code : English;
    }
}

/// <summary>Title and body in one language.</summary>
public record PushText(string Title, string Body);

/// <param name="Translations">
/// Text per language code, built once when the order action happens. Each device
/// receives the entry for its saved language; English <paramref name="Title"/> and
/// <paramref name="Body"/> are used when the entry or the language is unknown.
/// </param>
public record PushPayload(
    string Title,
    string Body,
    string Url,
    string Tag,
    Dictionary<string, PushText>? Translations = null)
{
    public PushText For(string? language)
    {
        var code = PushLanguages.Normalize(language);

        if (code != PushLanguages.English
            && Translations is not null
            && Translations.TryGetValue(code, out var text))
        {
            return text;
        }

        return new PushText(Title, Body);
    }
}

/// <summary>Outcome of one delivery attempt for a store's devices.</summary>
public record PushDeliveryResult(int Sent, int Failed, int Removed, bool Retryable)
{
    public static readonly PushDeliveryResult Nothing = new(0, 0, 0, false);
}

public interface IPushNotificationService
{
    /// <summary>True when VAPID keys are configured; otherwise every send is skipped.</summary>
    bool IsConfigured { get; }

    /// <summary>VAPID public key the browser subscribes with.</summary>
    string PublicKey { get; }

    Task SubscribeAsync(string userId, PushSubscriptionDTO dto);

    Task UnsubscribeAsync(string userId, string endpoint);

    /// <summary>Updates the alert language of the device with this push endpoint.</summary>
    Task UpdateLanguageAsync(string endpoint, string? language);

    /// <summary>Returns how many devices accepted the notification.</summary>
    Task<int> SendToUserAsync(string userId, PushPayload payload);

    /// <summary>Notifies the owners and employees subscribed for a store.</summary>
    Task<PushDeliveryResult> NotifyStoreAsync(Guid storeId, PushPayload payload);

    /// <summary>Registers a customer device for one order (no account needed).</summary>
    Task SubscribeOrderAsync(Guid orderId, PushSubscriptionDTO dto);

    Task UnsubscribeOrderAsync(Guid orderId, string endpoint);

    /// <summary>Notifies the customer devices that scanned this order's QR code.</summary>
    Task<PushDeliveryResult> NotifyOrderAsync(Guid orderId, PushPayload payload);

    /// <summary>Delivery health for the signed-in user's devices.</summary>
    Task<PushStatusDTO> GetStatusAsync(string userId);
}
