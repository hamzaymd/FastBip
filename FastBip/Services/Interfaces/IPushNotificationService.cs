using FastBip.DTOs.Push;

namespace FastBip.Services.Interfaces;

public record PushPayload(string Title, string Body, string Url, string Tag);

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
