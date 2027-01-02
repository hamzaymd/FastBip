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
        var created = await CreateOrderAsync(store, "27");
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

        // Customer: one alert right away, then a reminder every 15 s.
        var firstAlert = Assert.Single(_fixture.Queue.Calls,
            call => call.OrderId == created.Id && call.Alerts == 1);
        Assert.Null(firstAlert.Delay);
        Assert.Equal($"/order/{Token(created)}", firstAlert.Payload.Url);
        Assert.Equal($"order-ready-{created.Id}", firstAlert.Payload.Tag);

        var reminder = Assert.Single(_fixture.Queue.Calls,
            call => call.OrderId == created.Id && call.Alerts == OrderService.CustomerReminderAlerts);
        Assert.Equal(TimeSpan.FromSeconds(15), reminder.Delay);
        Assert.Equal(TimeSpan.FromSeconds(15), reminder.RepeatEvery);
        Assert.Equal($"/order/{Token(created)}", reminder.Payload.Url);
        Assert.Equal($"order-reminder-{created.Id}", reminder.Payload.Tag);
        Assert.StartsWith("Reminder:", reminder.Payload.Title);
    }

    [Fact]
    public async Task CompletingAnOrder_StopsItsPendingCustomerAlerts()
    {
        var store = await TestData.SeedStoreAsync(_fixture.Context);
        var created = await CreateOrderAsync(store, "33");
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
    public async Task NewOrder_StartsPreparing_AndAlertsOnlyStaff()
    {
        var store = await TestData.SeedStoreAsync(_fixture.Context);
        var created = await CreateOrderAsync(store, "29");

        Assert.Equal("Preparing", created.Status);

        await using var context = _fixture.Database.CreateContext();
        var stored = await context.Orders.AsNoTracking().SingleAsync(order => order.Id == created.Id);
        Assert.Equal(OrderStatus.Preparing, stored.Status);

        // Only the staff "new order" alert is queued; the customer gets no alert yet.
        Assert.DoesNotContain(_fixture.Queue.Calls, call => call.OrderId == created.Id);
        Assert.Single(_fixture.Queue.Calls, call => call.StoreId == store.Id);
    }

    [Fact]
    public async Task IllegalStatusChanges_AreRejected()
    {
        var store = await TestData.SeedStoreAsync(_fixture.Context);
        var created = await CreateOrderAsync(store, "28");

        // Preparing → Completed skips the pickup step.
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
        var created = await CreateOrderAsync(store, "30");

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
        var created = await CreateOrderAsync(store, "31");
        var token = Token(created);

        var lookup = await _fixture.Service.GetOrderByTokenAsync(token);

        Assert.NotNull(lookup);
        Assert.Equal("31", lookup!.OrderNumber);
        Assert.Equal("Preparing", lookup.Status);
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
    [InlineData("20")]   // physical Bipper range
    [InlineData("1521")]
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
        await CreateOrderAsync(store, "32");

        await Assert.ThrowsAsync<BadRequestException>(() => CreateOrderAsync(store, "32"));
    }

    [Fact]
    public async Task ActiveOrderNumber_IsEnforcedByTheDatabaseUnderConcurrency()
    {
        var store = await TestData.SeedStoreAsync(_fixture.Context);
        var first = await CreateOrderAsync(store, "32");

        // Two staff taps at the same instant: both pass the pre-check, so the
        // filtered unique index must reject the second live row.
        await using (var context = _fixture.Database.CreateContext())
        {
            context.Orders.Add(new Order
            {
                Id = Guid.NewGuid(),
                StoreId = store.Id,
                OrderNumber = "32",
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

        var reused = await CreateOrderAsync(store, "32");
        Assert.NotEqual(first.Id, reused.Id);
    }

    [Fact]
    public async Task MarkReadyBulk_MarksEveryOrderAndAlertsEachOne()
    {
        var store = await TestData.SeedStoreAsync(_fixture.Context);
        var first = await CreateOrderAsync(store, "41");
        var second = await CreateOrderAsync(store, "42");
        var third = await CreateOrderAsync(store, "43");
        _fixture.Queue.Calls.Clear();

        var results = await _fixture.Service.MarkReadyBulkAsync(
            [first.Id, second.Id, third.Id], ActorId, isAdmin: true);

        Assert.Equal(3, results.Count);
        Assert.All(results, result => Assert.True(result.Ok));
        Assert.All(results, result => Assert.Equal("Ready", result.Order?.Status));

        await using var context = _fixture.Database.CreateContext();
        var stored = await context.Orders
            .AsNoTracking()
            .Where(order => order.StoreId == store.Id)
            .ToListAsync();

        Assert.Equal(3, stored.Count);
        Assert.All(stored, order => Assert.Equal(OrderStatus.Ready, order.Status));
        Assert.All(stored, order => Assert.NotNull(order.ReadyAt));

        // Every order queues its own batch: one staff alert and the customer
        // alerts (first alert right away + repeated reminders).
        Assert.Equal(3, _fixture.Queue.Calls.Count(call => call.StoreId == store.Id));

        foreach (var created in new[] { first, second, third })
        {
            Assert.Single(_fixture.Queue.Calls,
                call => call.OrderId == created.Id && call.Alerts == 1);
            Assert.Single(_fixture.Queue.Calls,
                call => call.OrderId == created.Id && call.Alerts == OrderService.CustomerReminderAlerts);
        }
    }

    [Fact]
    public async Task MarkReadyBulk_ReportsBadOrdersWithoutStoppingTheOthers()
    {
        var store = await TestData.SeedStoreAsync(_fixture.Context);
        var pending = await CreateOrderAsync(store, "44");
        var alreadyReady = await CreateOrderAsync(store, "45");
        await _fixture.Service.ChangeStatusAsync(alreadyReady.Id, OrderStatus.Ready, ActorId, isAdmin: true);
        var unknown = Guid.NewGuid();

        var results = await _fixture.Service.MarkReadyBulkAsync(
            [alreadyReady.Id, pending.Id, alreadyReady.Id, unknown], ActorId, isAdmin: true);

        // Duplicate ids are handled once, in the order they were sent.
        Assert.Equal(3, results.Count);

        Assert.False(results[0].Ok);
        Assert.Null(results[0].Order);
        Assert.Contains("cannot be marked", results[0].Error);

        Assert.True(results[1].Ok);
        Assert.Equal("Ready", results[1].Order?.Status);
        Assert.Null(results[1].Error);

        Assert.False(results[2].Ok);
        Assert.Equal("Order not found.", results[2].Error);

        await using var context = _fixture.Database.CreateContext();
        var stored = await context.Orders.AsNoTracking().SingleAsync(order => order.Id == pending.Id);
        Assert.Equal(OrderStatus.Ready, stored.Status);
    }

    [Fact]
    public async Task MarkReadyBulk_RejectsAnEmptySelection()
    {
        await Assert.ThrowsAsync<BadRequestException>(() =>
            _fixture.Service.MarkReadyBulkAsync([], ActorId, isAdmin: true));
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
