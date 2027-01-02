using System.Net;
using System.Net.Http.Json;
using FastBip.Data;
using FastBip.DTOs.Order;
using FastBip.Middleware;
using FastBip.Models;
using FastBip.Services;
using FastBip.Services.Interfaces;
using FastBip.Tests.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FastBip.Tests.Integration;

/// <summary>
/// Regression tests for the production issues: FastBip numbers are distinct
/// from physical Bippers, public pages never change a status, and an old page
/// cannot follow a new order that reuses the same number after a cancel.
/// </summary>
public sealed class OrderSafetyRegressionTests : IClassFixture<FastBipApiFactory>
{
    private readonly FastBipApiFactory _factory;
    private readonly HttpClient _client;

    public OrderSafetyRegressionTests(FastBipApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task StoreLookup_IsBoundToTheOrderKey_AfterCancelAndNumberReuse()
    {
        var (storeId, first) = await CreateOrderAsync("25");

        // The customer typed 5 and got the order key for this exact order.
        var firstLookup = await _client.GetAsync($"/api/public/stores/{storeId}/orders/25");
        Assert.Equal(HttpStatusCode.OK, firstLookup.StatusCode);
        var firstBody = await firstLookup.Content.ReadFromJsonAsync<PublicOrderResponseDTO>();
        Assert.NotNull(firstBody);
        Assert.Equal(first.Id, firstBody!.OrderId);
        Assert.Equal("Preparing", firstBody.Status);
        var firstKey = firstBody.OrderKey;
        Assert.False(string.IsNullOrWhiteSpace(firstKey));

        // Staff cancel the order: the number is free again.
        using (var scope = _factory.CreateServiceScope())
        {
            var service = scope.ServiceProvider.GetRequiredService<IOrderService>();
            await service.ChangeStatusAsync(first.Id, OrderStatus.Cancelled, "test-admin", isAdmin: true);
        }

        Assert.Equal(HttpStatusCode.NotFound,
            (await _client.GetAsync($"/api/public/stores/{storeId}/orders/25")).StatusCode);

        // A new order takes the same number and staff mark it ready.
        var (_, second) = await CreateOrderAsync("25", storeId);
        using (var scope = _factory.CreateServiceScope())
        {
            var service = scope.ServiceProvider.GetRequiredService<IOrderService>();
            await service.ChangeStatusAsync(second.Id, OrderStatus.Ready, "test-admin", isAdmin: true);
        }

        // The old page polls with the old key: it must not see the new ready order.
        var stale = await _client.GetAsync(
            $"/api/public/stores/{storeId}/orders/25?key={Uri.EscapeDataString(firstKey!)}");
        Assert.Equal(HttpStatusCode.NotFound, stale.StatusCode);

        // A fresh lookup without a key sees the new order with its own key.
        var fresh = await _client.GetAsync($"/api/public/stores/{storeId}/orders/25");
        Assert.Equal(HttpStatusCode.OK, fresh.StatusCode);
        var freshBody = await fresh.Content.ReadFromJsonAsync<PublicOrderResponseDTO>();
        Assert.NotNull(freshBody);
        Assert.Equal(second.Id, freshBody!.OrderId);
        Assert.NotEqual(firstKey, freshBody.OrderKey);
        Assert.Equal("Ready", freshBody.Status);

        var withNewKey = await _client.GetAsync(
            $"/api/public/stores/{storeId}/orders/25?key={Uri.EscapeDataString(freshBody.OrderKey!)}");
        Assert.Equal(HttpStatusCode.OK, withNewKey.StatusCode);
    }

    [Fact]
    public async Task LegacyNumber_FromOldTickets_IsStillFound_AndNewOrdersRejectIt()
    {
        using (var scope = _factory.CreateServiceScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var store = await TestData.SeedStoreAsync(db);

            // An active order from the old 1–30 ticket range.
            var token = OrderLookup.GenerateSecureToken();
            var legacy = new Order
            {
                Id = Guid.NewGuid(),
                StoreId = store.Id,
                OrderNumber = "15",
                Status = OrderStatus.Pending,
                CustomerToken = token,
                CustomerTokenHash = TestData.TokenHash(token),
                CreatedAt = DateTime.UtcNow,
                ExpiresAt = DateTime.UtcNow.AddHours(24)
            };
            db.Orders.Add(legacy);
            await db.SaveChangesAsync();

            // The old ticket still resolves on the public lookup.
            var lookup = await _client.GetAsync($"/api/public/stores/{store.Id}/orders/15");
            Assert.Equal(HttpStatusCode.OK, lookup.StatusCode);
            var body = await lookup.Content.ReadFromJsonAsync<PublicOrderResponseDTO>();
            Assert.NotNull(body);
            Assert.Equal(legacy.Id, body!.OrderId);
            Assert.Equal("15", body.OrderNumber);

            // New orders cannot use a number from the physical Bipper 1–20 range.
            var service = scope.ServiceProvider.GetRequiredService<IOrderService>();
            await Assert.ThrowsAsync<FastBip.Errors.BadRequestException>(() =>
                service.CreateOrderAsync(
                    new CreateOrderDTO { StoreId = store.Id, OrderNumber = "15" },
                    "test-admin",
                    isAdmin: true));

            // The order pad offers the first employee block: 21–50.
            var available = await service.GetAvailableNumbersAsync(store.Id, "test-admin", isAdmin: true);
            var range = Assert.Single(available.Ranges);
            Assert.Equal(21, range.Start);
            Assert.Equal(50, range.End);
            Assert.Equal(Enumerable.Range(21, 30).ToList(), available.Available);
        }
    }

    [Fact]
    public async Task PublicPages_AndPushSubscribe_NeverChangeTheOrderStatus()
    {
        var (storeId, order) = await CreateOrderAsync("31");
        var token = order.CustomerUrl.Split('/').Last();

        // Scan / open the tracking page several times, on several "devices".
        for (var index = 0; index < 3; index++)
        {
            Assert.Equal(HttpStatusCode.OK,
                (await _client.GetAsync($"/api/public/orders/{token}")).StatusCode);
            Assert.Equal(HttpStatusCode.OK,
                (await _client.GetAsync($"/api/public/stores/{storeId}/orders/31")).StatusCode);
            Assert.Equal(HttpStatusCode.OK,
                (await _client.GetAsync($"/api/public/stores/{storeId}/orders")).StatusCode);
        }

        // Acknowledge and subscribe (push is off in tests, so subscribe is 503).
        await _client.PostAsync($"/api/public/orders/{token}/ack", null);
        await _client.PostAsJsonAsync($"/api/public/orders/{token}/subscribe", new
        {
            endpoint = "https://push.example.com/sub",
            keys = new { p256dh = "key", auth = "auth" }
        });
        await _client.PostAsync(
            $"/api/public/stores/{storeId}/orders/31/ack?key={Uri.EscapeDataString("fake")}", null);

        using var scope = _factory.CreateServiceScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var stored = await db.Orders.AsNoTracking().SingleAsync(row => row.Id == order.Id);

        Assert.Equal(OrderStatus.Preparing, stored.Status);
        Assert.Null(stored.ReadyAt);
    }

    [Fact]
    public async Task OnlyOneConcurrentReadyUpdateWins_AndQueuesOneAlertSet()
    {
        var (_, order) = await CreateOrderAsync("34");

        using var scope = _factory.CreateServiceScope();
        var service = scope.ServiceProvider.GetRequiredService<IOrderService>();

        var results = await Task.WhenAll(
            TryMarkReadyAsync(service, order.Id),
            TryMarkReadyAsync(service, order.Id));

        // Exactly one call wins; the other is rejected as a conflict.
        Assert.Equal(1, results.Count(ok => ok));

        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var stored = await db.Orders.AsNoTracking().SingleAsync(row => row.Id == order.Id);
        Assert.Equal(OrderStatus.Ready, stored.Status);

        var alerts = await db.PushOutbox.AsNoTracking()
            .Where(item => item.OrderId == order.Id && item.Tag == $"order-ready-{order.Id}")
            .ToListAsync();
        Assert.Single(alerts);
    }

    [Fact]
    public void OrderLabel_IsPlainDigits_InTheFastBipRange()
    {
        // FastBip uses 21–1520, so a ticket can never show a physical Bipper 1–20.
        Assert.Equal("25", OrderService.OrderLabel("25"));
        Assert.Equal("32", OrderService.OrderLabel("32"));
        Assert.Equal("50", OrderService.OrderLabel("50"));
        Assert.Equal(21, OrderLookup.MinOrderNumber);
        Assert.Equal(1520, OrderLookup.MaxOrderNumber);
        Assert.Null(OrderLookup.NormalizeOrderNumber("0"));
        Assert.Null(OrderLookup.NormalizeOrderNumber("1521"));
        Assert.Equal("25", OrderLookup.NormalizeOrderNumber(" 25 "));
        // Legacy 1–30 tickets still resolve on the public lookup.
        Assert.Equal("5", OrderLookup.NormalizeOrderNumber("5"));
        Assert.Equal("21", OrderLookup.NormalizeOrderNumber("21"));
    }

    [Fact]
    public async Task PublicConfig_ReturnsTheConfiguredBaseUrl()
    {
        var response = await _client.GetAsync("/api/public/config");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<Dictionary<string, string>>();
        Assert.NotNull(body);
        Assert.Equal("https://frontend.test", body!["baseUrl"]);
    }

    [Fact]
    public async Task LegacyHost_RedirectsToCanonicalBaseUrl_KeepingPathAndQuery()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Frontend:BaseUrl"] = "https://new.example",
                ["Frontend:LegacyHosts:0"] = "old.example"
            })
            .Build();

        var nextCalled = false;
        var middleware = new LegacyHostRedirectMiddleware(
            context =>
            {
                nextCalled = true;
                return Task.CompletedTask;
            },
            configuration);

        var legacy = new DefaultHttpContext();
        legacy.Request.Method = HttpMethods.Get;
        legacy.Request.Host = new HostString("old.example");
        legacy.Request.Path = "/order/abc-token";
        legacy.Request.QueryString = new QueryString("?from=qr");

        await middleware.InvokeAsync(legacy);

        Assert.False(nextCalled);
        Assert.Equal(StatusCodes.Status301MovedPermanently, legacy.Response.StatusCode);
        Assert.Equal(
            "https://new.example/order/abc-token?from=qr",
            legacy.Response.Headers.Location.ToString());

        var current = new DefaultHttpContext();
        current.Request.Method = HttpMethods.Get;
        current.Request.Host = new HostString("new.example");
        current.Request.Path = "/order/abc-token";

        await middleware.InvokeAsync(current);
        Assert.True(nextCalled);
    }

    private static async Task<bool> TryMarkReadyAsync(IOrderService service, Guid orderId)
    {
        try
        {
            await service.ChangeStatusAsync(orderId, OrderStatus.Ready, "test-admin", isAdmin: true);
            return true;
        }
        catch (FastBip.Errors.ConflictException)
        {
            return false;
        }
    }

    private async Task<(Guid StoreId, OrderResponseDTO Order)> CreateOrderAsync(
        string number,
        Guid? storeId = null)
    {
        using var scope = _factory.CreateServiceScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var id = storeId ?? (await TestData.SeedStoreAsync(db)).Id;

        var service = scope.ServiceProvider.GetRequiredService<IOrderService>();
        var created = await service.CreateOrderAsync(
            new CreateOrderDTO { StoreId = id, OrderNumber = number },
            userId: "test-admin",
            isAdmin: true);

        return (id, created);
    }
}
