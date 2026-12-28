using FastBip.DTOs.Order;
using FastBip.Errors;
using FastBip.Models;
using FastBip.Services;
using FastBip.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace FastBip.Tests.Unit;

/// <summary>
/// Unit tests for the order rules that drive notifications: which status changes
/// are legal, what is queued when an order becomes ready, what the customer ack
/// stops, and how the public QR token resolves to an order.
/// <para>
/// Every call passes <c>isAdmin: true</c>, so the store-access check is satisfied
/// without a signed-in user: these tests are about the order rules, not auth.
/// </para>
/// </summary>
public sealed class OrderServiceTests : IDisposable
{
    private const string ActorId = "test-admin";

    private readonly OrderServiceFixture _fixture = new();

    public void Dispose() => _fixture.Dispose();

    [Fact]
    public async Task MarkingReady_AlertsStaffOnceAndTheCustomerRepeatedly()
    {
        var store = await TestData.SeedStoreAsync(_fixture.Context);
        var created = await CreateOrderAsync(store, "7");
        _fixture.Queue.Calls.Clear(); // drop the "new order" staff alert

        var updated = await _fixture.Service.ChangeStatusAsync(
            created.Id, OrderStatus.Ready, ActorId, isAdmin: true);

        Assert.NotNull(updated);
        Assert.Equal("Ready", updated!.Status);
        Assert.NotNull(updated.ReadyAt);

        // Staff: one alert, because the order board is already in front of them.
        var staffAlert = Assert.Single(_fixture.Queue.Calls, call => call.StoreId == store.Id);
        Assert.Equal(1, staffAlert.Alerts);
        Assert.Equal($"/orders", staffAlert.Payload.Url);

        // Customer: 45 deliveries, because a phone may be in a pocket or on silent.
        var customerAlert = Assert.Single(
            _fixture.Queue.Calls, call => call.OrderId == created.Id && call.Alerts == 45);
        Assert.Null(customerAlert.Delay);
        Assert.Equal($"/order/{Token(created)}", customerAlert.Payload.Url);
        Assert.Equal($"order-ready-{created.Id}", customerAlert.Payload.Tag);

        // Then one delayed reminder, in case the whole burst was missed.
        var reminder = Assert.Single(
            _fixture.Queue.Calls, call => call.OrderId == created.Id && call.Alerts == 1);
        Assert.Equal(OrderService.CustomerReminderDelay, reminder.Delay);
        Assert.Equal($"/order/{Token(created)}", reminder.Payload.Url);
        Assert.Equal($"order-reminder-{created.Id}", reminder.Payload.Tag);
        Assert.StartsWith("Reminder:", reminder.Payload.Title);
    }

    [Fact]
    public async Task CompletingAnOrder_StopsItsPendingCustomerAlerts()
    {
        var store = await TestData.SeedStoreAsync(_fixture.Context);
        var created = await CreateOrderAsync(store, "13");
        await _fixture.Service.ChangeStatusAsync(created.Id, OrderStatus.Ready, ActorId, isAdmin: true);

        _fixture.Context.PushOutbox.Add(Pending(created.Id));
        _fixture.Context.PushOutbox.Add(Pending(Guid.NewGuid()));
        await _fixture.Context.SaveChangesAsync();

        await _fixture.Service.ChangeStatusAsync(created.Id, OrderStatus.Completed, ActorId, isAdmin: true);

        await using var context = _fixture.Database.CreateContext();
        var rows = await context.PushOutbox.AsNoTracking().Where(item => item.OrderId != null).ToListAsync();
        var mine = rows.Where(item => item.OrderId == created.Id).ToList();

        Assert.NotEmpty(mine);
        Assert.All(mine, item => Assert.NotNull(item.CompletedAt));
        Assert.All(mine, item => Assert.Null(item.AcknowledgedAt));
        Assert.Contains(rows, item => item.OrderId != created.Id && item.CompletedAt == null);
    }

    [Fact]
    public async Task MarkingPreparing_DoesNotNotifyTheCustomer()
    {
        var store = await TestData.SeedStoreAsync(_fixture.Context);
        var created = await CreateOrderAsync(store, "9");
        _fixture.Queue.Calls.Clear();

        await _fixture.Service.ChangeStatusAsync(
            created.Id, OrderStatus.Preparing, ActorId, isAdmin: true);

        Assert.Empty(_fixture.Queue.Calls);
    }

    [Fact]
    public async Task IllegalStatusChanges_AreRejected()
    {
        var store = await TestData.SeedStoreAsync(_fixture.Context);
        var created = await CreateOrderAsync(store, "8");

        // Pending → Completed skips the pickup step.
        await Assert.ThrowsAsync<ConflictException>(() =>
            _fixture.Service.ChangeStatusAsync(created.Id, OrderStatus.Completed, ActorId, isAdmin: true));

        await _fixture.Service.ChangeStatusAsync(created.Id, OrderStatus.Ready, ActorId, isAdmin: true);

        // Ready → Ready is not a move, and a ready order cannot go back to preparing.
        await Assert.ThrowsAsync<ConflictException>(() =>
            _fixture.Service.ChangeStatusAsync(created.Id, OrderStatus.Ready, ActorId, isAdmin: true));

        await Assert.ThrowsAsync<ConflictException>(() =>
            _fixture.Service.ChangeStatusAsync(created.Id, OrderStatus.Preparing, ActorId, isAdmin: true));
    }

    [Fact]
    public async Task Acknowledge_StopsOnlyThePendingAlertsOfThatOrder()
    {
        var store = await TestData.SeedStoreAsync(_fixture.Context);
        var created = await CreateOrderAsync(store, "10");

        var pendingMine = Pending(created.Id);
        var pendingOtherOrder = Pending(Guid.NewGuid());
        var alreadyFinished = Pending(created.Id, completedAt: DateTime.UtcNow.AddMinutes(-5));

        _fixture.Context.PushOutbox.AddRange(pendingMine, pendingOtherOrder, alreadyFinished);
        await _fixture.Context.SaveChangesAsync();

        await _fixture.Service.AcknowledgeOrderPushAsync(created.Id);

        // ExecuteUpdate bypasses the change tracker, so read the rows back fresh.
        await using var context = _fixture.Database.CreateContext();
        var rows = await context.PushOutbox
            .AsNoTracking()
            .ToDictionaryAsync(item => item.Id);

        Assert.NotNull(rows[pendingMine.Id].CompletedAt);
        Assert.NotNull(rows[pendingMine.Id].AcknowledgedAt);

        // Another order keeps its repeats.
        Assert.Null(rows[pendingOtherOrder.Id].CompletedAt);

        // An already completed row is left exactly as it was.
        Assert.Equal(alreadyFinished.CompletedAt, rows[alreadyFinished.Id].CompletedAt);
    }

    [Fact]
    public async Task PublicToken_ResolvesUntilTheLinkExpires()
    {
        var store = await TestData.SeedStoreAsync(_fixture.Context);
        var created = await CreateOrderAsync(store, "11");
        var token = Token(created);

        var lookup = await _fixture.Service.GetOrderByTokenAsync(token);

        Assert.NotNull(lookup);
        Assert.Equal("11", lookup!.OrderNumber);
        Assert.Equal("Pending", lookup.Status);
        Assert.Equal(store.Name, lookup.StoreName);
        Assert.Equal(created.Id, await _fixture.Service.GetActiveOrderIdAsync(token));

        // The retention job deletes old orders; an expired link must already be gone.
        var order = await _fixture.Context.Orders.SingleAsync(row => row.Id == created.Id);
        order.ExpiresAt = DateTime.UtcNow.AddMinutes(-1);
        await _fixture.Context.SaveChangesAsync();

        Assert.Null(await _fixture.Service.GetOrderByTokenAsync(token));
        Assert.Null(await _fixture.Service.GetActiveOrderIdAsync(token));

        Assert.Null(await _fixture.Service.GetOrderByTokenAsync("   "));
        Assert.Null(await _fixture.Service.GetOrderByTokenAsync("not-a-real-token"));
    }

    [Theory]
    [InlineData("01")]   // one number must have one representation
    [InlineData("0")]
    [InlineData("31")]
    [InlineData("abc")]
    [InlineData("")]
    public async Task CreateOrder_RejectsMalformedNumbers(string number)
    {
        var store = await TestData.SeedStoreAsync(_fixture.Context);

        await Assert.ThrowsAsync<BadRequestException>(() =>
            _fixture.Service.CreateOrderAsync(
                new CreateOrderDTO { StoreId = store.Id, OrderNumber = number },
                ActorId,
                isAdmin: true));
    }

    [Fact]
    public async Task CreateOrder_RejectsANumberAnActiveOrderUses()
    {
        var store = await TestData.SeedStoreAsync(_fixture.Context);
        await CreateOrderAsync(store, "12");

        await Assert.ThrowsAsync<BadRequestException>(() => CreateOrderAsync(store, "12"));
    }

    [Fact]
    public async Task ActiveOrderNumber_IsEnforcedByTheDatabaseUnderConcurrency()
    {
        var store = await TestData.SeedStoreAsync(_fixture.Context);
        var first = await CreateOrderAsync(store, "12");

        // Two staff taps at the same instant: both pass the pre-check, so the
        // filtered unique index must reject the second live row.
        await using (var context = _fixture.Database.CreateContext())
        {
            context.Orders.Add(new Order
            {
                Id = Guid.NewGuid(),
                StoreId = store.Id,
                OrderNumber = "12",
                Status = OrderStatus.Pending,
                CustomerToken = "duplicate-token",
                CustomerTokenHash = TestData.TokenHash("duplicate-token"),
                CreatedAt = DateTime.UtcNow,
                ExpiresAt = DateTime.UtcNow.AddHours(24)
            });

            await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
        }

        // Once the first order is completed the number is free again: the index
        // only covers live orders (Pending, Ready, Preparing).
        await _fixture.Service.ChangeStatusAsync(first.Id, OrderStatus.Ready, ActorId, isAdmin: true);
        await _fixture.Service.ChangeStatusAsync(first.Id, OrderStatus.Completed, ActorId, isAdmin: true);

        var reused = await CreateOrderAsync(store, "12");
        Assert.NotEqual(first.Id, reused.Id);
    }

    // ── Helpers ─────────────────────────────────────────────────────

    private Task<OrderResponseDTO> CreateOrderAsync(Store store, string number) =>
        _fixture.Service.CreateOrderAsync(
            new CreateOrderDTO { StoreId = store.Id, OrderNumber = number },
            ActorId,
            isAdmin: true);

    private static string Token(OrderResponseDTO order) => order.CustomerUrl.Split('/').Last();

    private static PushOutboxItem Pending(Guid orderId, DateTime? completedAt = null) => new()
    {
        OrderId = orderId,
        Title = "Order is ready",
        Body = "Your order is ready for pickup.",
        Url = "/order/token",
        Tag = $"order-ready-{orderId}",
        RemainingAlerts = 3,
        CompletedAt = completedAt
    };
}
