using FastBip.DTOs.Order;
using FastBip.Models;
using FastBip.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace FastBip.Tests.Unit;

/// <summary>
/// The permanent store QR code names a store, not one order. These tests cover
/// the "type your number" lookup: only live orders answer, numbers outside
/// the supported ranges are rejected, and acknowledging by number stops the ready repeats.
/// </summary>
public sealed class OrderLookupTests : IDisposable
{
    private const string ActorId = "test-admin";

    private readonly OrderServiceFixture _fixture = new();

    public void Dispose() => _fixture.Dispose();

    [Fact]
    public async Task StoreOrder_ByNumber_FindsTheLiveOrder()
    {
        var store = await TestData.SeedStoreAsync(_fixture.Context);
        var created = await _fixture.Service.CreateOrderAsync(
            new CreateOrderDTO { StoreId = store.Id, OrderNumber = "27" },
            ActorId,
            isAdmin: true);

        var lookup = await _fixture.Service.GetLatestOrderAsync(store.Id, " 27 ");

        Assert.NotNull(lookup);
        Assert.Equal("27", lookup!.OrderNumber);
        Assert.Equal("Preparing", lookup.Status);
        Assert.Equal(store.Name, lookup.StoreName);
        Assert.NotEqual(created.Id, Guid.Empty);
    }

    [Fact]
    public async Task StoreOrder_ByNumber_RejectsUnknownAndOutOfRangeNumbers()
    {
        var store = await TestData.SeedStoreAsync(_fixture.Context);

        Assert.Null(await _fixture.Service.GetLatestOrderAsync(store.Id, "0"));
        Assert.Null(await _fixture.Service.GetLatestOrderAsync(store.Id, "1521"));
        Assert.Null(await _fixture.Service.GetLatestOrderAsync(store.Id, "abc"));
        Assert.Null(await _fixture.Service.GetLatestOrderAsync(Guid.NewGuid(), "21"));
    }

    [Fact]
    public async Task StoreOrder_ByNumber_HidesCollectedAndCancelledOrders()
    {
        var store = await TestData.SeedStoreAsync(_fixture.Context);
        var created = await _fixture.Service.CreateOrderAsync(
            new CreateOrderDTO { StoreId = store.Id, OrderNumber = "25" },
            ActorId,
            isAdmin: true);

        await _fixture.Service.ChangeStatusAsync(created.Id, OrderStatus.Ready, ActorId, true);
        await _fixture.Service.ChangeStatusAsync(created.Id, OrderStatus.Completed, ActorId, true);

        Assert.Null(await _fixture.Service.GetLatestOrderAsync(store.Id, "25"));

        // A new order with the same number is shown again.
        await _fixture.Service.CreateOrderAsync(
            new CreateOrderDTO { StoreId = store.Id, OrderNumber = "25" },
            ActorId,
            isAdmin: true);

        var lookup = await _fixture.Service.GetLatestOrderAsync(store.Id, "25");
        Assert.NotNull(lookup);
        Assert.Equal("Preparing", lookup!.Status);
    }

    [Fact]
    public async Task StoreBoard_ListsOnlyLiveNumbers()
    {
        var store = await TestData.SeedStoreAsync(_fixture.Context);
        var pending = await _fixture.Service.CreateOrderAsync(
            new CreateOrderDTO { StoreId = store.Id, OrderNumber = "21" },
            ActorId,
            isAdmin: true);
        var ready = await _fixture.Service.CreateOrderAsync(
            new CreateOrderDTO { StoreId = store.Id, OrderNumber = "22" },
            ActorId,
            isAdmin: true);

        await _fixture.Service.ChangeStatusAsync(ready.Id, OrderStatus.Ready, ActorId, true);
        await _fixture.Service.ChangeStatusAsync(ready.Id, OrderStatus.Completed, ActorId, true);

        var board = await _fixture.Service.GetPublicStoreOrdersAsync(store.Id);

        Assert.Single(board);
        Assert.Equal("21", board[0].OrderNumber);
        Assert.Equal("Preparing", board[0].Status);
        Assert.Equal("21", pending.OrderNumber);
    }

    [Fact]
    public async Task AcknowledgeByNumber_StopsTheReadyRepeatsOfThatOrder()
    {
        var store = await TestData.SeedStoreAsync(_fixture.Context);
        var created = await _fixture.Service.CreateOrderAsync(
            new CreateOrderDTO { StoreId = store.Id, OrderNumber = "29" },
            ActorId,
            isAdmin: true);

        await _fixture.Service.ChangeStatusAsync(created.Id, OrderStatus.Ready, ActorId, true);

        var lookup = await _fixture.Service.GetLatestOrderAsync(store.Id, "29");
        Assert.NotNull(lookup!.OrderKey);

        // A wrong key must not stop the customer's alerts.
        Assert.False(await _fixture.Service.AcknowledgeOrderNumberAsync(store.Id, "29", "wrong-key"));
        Assert.False(await _fixture.Service.AcknowledgeOrderNumberAsync(store.Id, "29", null));

        // Queue a pending alert the way the worker does, then read fresh: the
        // acknowledge uses ExecuteUpdate, which bypasses the change tracker.
        _fixture.Context.PushOutbox.Add(new PushOutboxItem
        {
            OrderId = created.Id,
            Title = "Order is ready",
            Body = "Your order is ready for pickup.",
            Url = "/order/token",
            Tag = $"order-ready-{created.Id}",
            RemainingAlerts = 44
        });
        await _fixture.Context.SaveChangesAsync();

        var acknowledged = await _fixture.Service.AcknowledgeOrderNumberAsync(
            store.Id, "29", lookup.OrderKey);

        Assert.True(acknowledged);

        await using (var context = _fixture.Database.CreateContext())
        {
            var alert = await context.PushOutbox
                .AsNoTracking()
                .SingleAsync(item => item.OrderId == created.Id);

            Assert.NotNull(alert.CompletedAt);
            Assert.NotNull(alert.AcknowledgedAt);
        }
    }
}
