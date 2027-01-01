using FastBip.Services;
using FastBip.Services.Interfaces;
using Xunit;

namespace FastBip.Tests.Unit;

public sealed class StoreEventBusTests
{
    [Fact]
    public async Task Publish_ReachesOnlySubscribersOfThatStore()
    {
        var bus = new StoreEventBus();
        var storeA = Guid.NewGuid();
        var storeB = Guid.NewGuid();

        using var subA = bus.Subscribe(storeA);
        using var subB = bus.Subscribe(storeB);

        bus.Publish(storeA, new StoreEvent(StoreEventKinds.OrdersChanged, "7", "Preparing"));

        var received = await subA.Reader.ReadAsync();
        Assert.Equal(StoreEventKinds.OrdersChanged, received.Kind);
        Assert.Equal("7", received.OrderNumber);
        Assert.Equal("Preparing", received.Status);
        Assert.False(subB.Reader.TryRead(out _));
    }

    [Fact]
    public void DisposedSubscription_DoesNotReceiveEvents()
    {
        var bus = new StoreEventBus();
        var storeId = Guid.NewGuid();
        var subscription = bus.Subscribe(storeId);

        subscription.Dispose();
        bus.Publish(storeId, new StoreEvent(StoreEventKinds.OrdersChanged, "1", "Pending"));

        Assert.False(subscription.Reader.TryRead(out _));
    }
}
