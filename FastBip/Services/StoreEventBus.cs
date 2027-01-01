using System.Collections.Concurrent;
using System.Threading.Channels;
using FastBip.Services.Interfaces;

namespace FastBip.Services;

public sealed class StoreEventBus : IStoreEventBus
{
    private readonly ConcurrentDictionary<Guid, ConcurrentDictionary<Guid, Channel<StoreEvent>>> _stores = new();

    public void Publish(Guid storeId, StoreEvent storeEvent)
    {
        if (!_stores.TryGetValue(storeId, out var subscribers))
            return;

        foreach (var channel in subscribers.Values)
            channel.Writer.TryWrite(storeEvent);
    }

    public StoreEventSubscription Subscribe(Guid storeId)
    {
        var id = Guid.NewGuid();
        var channel = Channel.CreateBounded<StoreEvent>(new BoundedChannelOptions(16)
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleReader = true,
            SingleWriter = false
        });

        var subscribers = _stores.GetOrAdd(
            storeId,
            _ => new ConcurrentDictionary<Guid, Channel<StoreEvent>>());

        subscribers[id] = channel;

        return new StoreEventSubscription(channel.Reader, () =>
        {
            subscribers.TryRemove(id, out _);
            channel.Writer.TryComplete();

            // Do not keep an empty store entry for the life of the process.
            if (subscribers.IsEmpty)
                _stores.TryRemove(new KeyValuePair<Guid, ConcurrentDictionary<Guid, Channel<StoreEvent>>>(storeId, subscribers));
        });
    }
}
