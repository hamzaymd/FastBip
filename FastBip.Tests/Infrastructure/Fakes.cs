using FastBip.DTOs.Push;
using FastBip.Services.Interfaces;

namespace FastBip.Tests.Infrastructure;

/// <summary>
/// A delivery result the test chooses, e.g. "one device accepted it" or
/// "the push service answered 500, retry later".
/// </summary>
public sealed class FakePushNotificationService : IPushNotificationService
{
    public sealed record Call(Guid? StoreId, Guid? OrderId, PushPayload Payload);

    public List<Call> Calls { get; } = [];

    /// <summary>What every send returns. Defaults to one successful device.</summary>
    public PushDeliveryResult Result { get; set; } = new(Sent: 1, Failed: 0, Removed: 0, Retryable: false);

    public bool IsConfigured => true;

    public string PublicKey => "test-public-key";

    public Task<PushDeliveryResult> NotifyStoreAsync(Guid storeId, PushPayload payload)
    {
        Calls.Add(new Call(storeId, null, payload));
        return Task.FromResult(Result);
    }

    public Task<PushDeliveryResult> NotifyOrderAsync(Guid orderId, PushPayload payload)
    {
        Calls.Add(new Call(null, orderId, payload));
        return Task.FromResult(Result);
    }

    public Task<int> SendToUserAsync(string userId, PushPayload payload) =>
        Task.FromResult(Result.Sent);

    public Task SubscribeAsync(string userId, PushSubscriptionDTO dto) => Task.CompletedTask;

    public Task UnsubscribeAsync(string userId, string endpoint) => Task.CompletedTask;

    public Task UpdateLanguageAsync(string endpoint, string? language) => Task.CompletedTask;

    public Task SubscribeOrderAsync(Guid orderId, PushSubscriptionDTO dto) => Task.CompletedTask;

    public Task UnsubscribeOrderAsync(Guid orderId, string endpoint) => Task.CompletedTask;

    public Task<PushStatusDTO> GetStatusAsync(string userId) => Task.FromResult(new PushStatusDTO());
}

/// <summary>
/// Records what an order action asked to notify, so a test can assert on the
/// intent without a database, a worker or a push provider.
/// </summary>
public sealed class RecordingPushQueue : IPushNotificationQueue
{
    public sealed record Call(
        Guid? StoreId,
        Guid? OrderId,
        PushPayload Payload,
        int Alerts,
        TimeSpan? Delay = null,
        TimeSpan? RepeatEvery = null);

    public List<Call> Calls { get; } = [];

    public Task EnqueueAsync(Guid storeId, PushPayload payload)
    {
        Calls.Add(new Call(storeId, null, payload, Alerts: 1));
        return Task.CompletedTask;
    }

    public Task EnqueueOrderAsync(
        Guid orderId,
        PushPayload payload,
        int alerts = 1,
        TimeSpan? delay = null,
        TimeSpan? repeatEvery = null)
    {
        Calls.Add(new Call(null, orderId, payload, alerts, delay, repeatEvery));
        return Task.CompletedTask;
    }
}

/// <summary>
/// Captures outgoing email instead of talking to an SMTP server. Tests can also
/// switch it off to check the "email is not configured" answer.
/// </summary>
public sealed class FakeEmailService : IEmailService
{
    public bool IsConfigured { get; set; } = true;

    public List<EmailMessage> Messages { get; } = [];

    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        Messages.Add(message);
        return Task.CompletedTask;
    }
}
