using System.Threading.Channels;

namespace FastBip.Services.Interfaces;

/// <summary>What changed at a store; the pages reload their data on any event.</summary>
public sealed record StoreEvent(string Kind, string OrderNumber, string Status);

public static class StoreEventKinds
{
    public const string OrdersChanged = "orders";
}

/// <summary>
/// In-memory fan-out of order changes per store. Every signed-in staff member
/// watching a store gets the same event, so the board and the kitchen update
/// without a page refresh. One app instance serves all requests, so a process
/// bus is enough; the 5 s polling in the pages stays as a fallback.
/// </summary>
public interface IStoreEventBus
{
    void Publish(Guid storeId, StoreEvent storeEvent);

    /// <summary>Caller must dispose the subscription to release its channel.</summary>
    StoreEventSubscription Subscribe(Guid storeId);
}

public sealed class StoreEventSubscription : IDisposable
{
    private readonly Action _onDispose;

    public StoreEventSubscription(ChannelReader<StoreEvent> reader, Action onDispose)
    {
        Reader = reader;
        _onDispose = onDispose;
    }

    public ChannelReader<StoreEvent> Reader { get; }

    public void Dispose() => _onDispose();
}
