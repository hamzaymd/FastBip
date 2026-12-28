using FastBip.Services.Interfaces;

namespace FastBip.Services.Interfaces;

public interface IPushNotificationQueue
{
    /// <summary>
    /// Stores the notification and returns. Delivery happens on the background
    /// worker, so an order request never waits on FCM/APNs. A failure to queue is
    /// logged and swallowed: it must not break the order action.
    /// </summary>
    Task EnqueueAsync(Guid storeId, PushPayload payload);

    /// <summary>
    /// Queues a notification for the customer devices of one order. <paramref name="alerts"/>
    /// is how many times it is delivered while the customer has not opened the order.
    /// <paramref name="delay"/> postpones the first delivery (used for a reminder).
    /// <paramref name="repeatEvery"/> is the gap between repeats (default 10 s).
    /// </summary>
    Task EnqueueOrderAsync(
        Guid orderId,
        PushPayload payload,
        int alerts = 1,
        TimeSpan? delay = null,
        TimeSpan? repeatEvery = null);
}
