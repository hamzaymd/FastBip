using System.Net;
using System.Net.Http.Json;
using FastBip.Data;
using FastBip.DTOs.Order;
using FastBip.DTOs.Push;
using FastBip.Models;
using FastBip.Services;
using FastBip.Services.Interfaces;
using FastBip.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FastBip.Tests.Integration;

/// <summary>
/// End-to-end tests for the customer tracking API the QR code points at.
/// <para>
/// These go through the real HTTP pipeline: routing, JSON binding, validation,
/// the public [AllowAnonymous] endpoints and the [Authorize] ones. Only the
/// database and the background workers are test doubles (see
/// <see cref="FastBipApiFactory"/>).
/// </para>
/// <para>
/// Orders are created through <see cref="IOrderService"/> so the QR token is the
/// one production generates; the tests then act like the customer's phone.
/// </para>
/// </summary>
public sealed class PublicOrderApiTests : IClassFixture<FastBipApiFactory>
{
    private readonly FastBipApiFactory _factory;
    private readonly HttpClient _client;

    public PublicOrderApiTests(FastBipApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task TrackingLink_ShowsNumberStatusAndStore()
    {
        var order = await CreateOrderAsync("112");

        var response = await _client.GetAsync($"/api/public/orders/{order.Token}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<PublicOrderResponseDTO>();
        Assert.NotNull(body);
        Assert.Equal("112", body!.OrderNumber);
        Assert.Equal("Preparing", body.Status);
        Assert.Equal(order.StoreName, body.StoreName);
        Assert.True(body.ExpiresAt > DateTime.UtcNow);
    }

    [Fact]
    public async Task TrackingLink_UnknownToken_Returns404()
    {
        var response = await _client.GetAsync("/api/public/orders/not-a-real-token");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Acknowledge_StopsTheRepeatsOfThatOrder()
    {
        var order = await CreateOrderAsync("113");

        // Staff mark it ready: one first alert and a reminder every 15 s.
        await MarkReadyAsync(order.Id);

        var queued = await ReadCustomerAlertAsync(order.Id);
        Assert.Equal(0, queued.RemainingAlerts);
        Assert.Null(queued.CompletedAt);

        // The customer's page calls this as soon as it is open.
        var response = await _client.PostAsync($"/api/public/orders/{order.Token}/ack", null);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        var acked = await ReadCustomerAlertAsync(order.Id);
        Assert.NotNull(acked.CompletedAt);
        Assert.NotNull(acked.AcknowledgedAt);

        // The reminder series queued at the same time is stopped too.
        var reminder = await ReadCustomerReminderAsync(order.Id);
        Assert.Equal(OrderService.CustomerReminderAlerts - 1, reminder.RemainingAlerts);
        Assert.Equal(15, reminder.RepeatIntervalSeconds);
        Assert.NotNull(reminder.CompletedAt);
        Assert.NotNull(reminder.AcknowledgedAt);
    }

    [Fact]
    public async Task Acknowledge_UnknownToken_IsStillNoContent()
    {
        // The page calls ack blindly (on mount and on focus), so an expired or
        // stale token must not surface an error - and must not leak existence.
        var response = await _client.PostAsync("/api/public/orders/unknown/ack", null);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task CustomerSubscribe_WhenPushIsNotConfigured_Returns503()
    {
        var order = await CreateOrderAsync("114");

        var response = await _client.PostAsJsonAsync(
            $"/api/public/orders/{order.Token}/subscribe",
            new PushSubscriptionDTO
            {
                Endpoint = "https://push.example.com/subscription",
                Keys = new PushKeysDTO { P256dh = "p256dh-key", Auth = "auth-secret" }
            });

        // The test environment has no VAPID keys: the API must say so instead of
        // silently pretending the device is subscribed.
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    [Fact]
    public async Task CustomerUnsubscribe_UnknownToken_Returns404()
    {
        var response = await _client.SendAsync(new HttpRequestMessage(
            HttpMethod.Delete,
            "/api/public/orders/unknown/subscribe")
        {
            Content = JsonContent.Create(new PushUnsubscribeDTO
            {
                Endpoint = "https://push.example.com/subscription"
            })
        });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task PushKey_IsPublicAndReportsPushDisabled()
    {
        var response = await _client.GetAsync("/api/push/key");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<PushPublicKeyDTO>();
        Assert.NotNull(body);
        Assert.False(body!.Enabled);
        Assert.Equal(string.Empty, body.PublicKey);
    }

    [Fact]
    public async Task StaffPushEndpoints_RequireAuthentication()
    {
        // Knowing the routes must not be enough to read delivery health or
        // register a device against another account.
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await _client.GetAsync("/api/push/status")).StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized,
            (await _client.PostAsJsonAsync("/api/push/subscribe", new PushSubscriptionDTO
            {
                Endpoint = "https://push.example.com/subscription",
                Keys = new PushKeysDTO { P256dh = "p256dh-key", Auth = "auth-secret" }
            })).StatusCode);
    }

    // ── Helpers ─────────────────────────────────────────────────────

    private sealed record SeededOrder(Guid Id, string Token, string StoreName);

    /// <summary>
    /// Creates a store and an order through the real service, exactly like the
    /// order pad does, then returns the token from the generated customer URL.
    /// </summary>
    private async Task<SeededOrder> CreateOrderAsync(string number)
    {
        using var scope = _factory.CreateServiceScope();

        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var store = await TestData.SeedStoreAsync(db);

        var service = scope.ServiceProvider.GetRequiredService<IOrderService>();
        var created = await service.CreateOrderAsync(
            new CreateOrderDTO { StoreId = store.Id, OrderNumber = number },
            userId: "integration-test-admin",
            isAdmin: true);

        var token = created.CustomerUrl.Split('/').Last();

        return new SeededOrder(created.Id, token, store.Name);
    }

    private async Task MarkReadyAsync(Guid orderId)
    {
        using var scope = _factory.CreateServiceScope();

        var service = scope.ServiceProvider.GetRequiredService<IOrderService>();
        await service.ChangeStatusAsync(orderId, OrderStatus.Ready, "integration-test-admin", isAdmin: true);
    }

    private async Task<PushOutboxItem> ReadCustomerAlertAsync(Guid orderId)
    {
        using var scope = _factory.CreateServiceScope();

        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.PushOutbox
            .AsNoTracking()
            .SingleAsync(item => item.OrderId == orderId && item.Tag.StartsWith("order-ready-"));
    }

    private async Task<PushOutboxItem> ReadCustomerReminderAsync(Guid orderId)
    {
        using var scope = _factory.CreateServiceScope();

        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.PushOutbox
            .AsNoTracking()
            .SingleAsync(item => item.OrderId == orderId && item.Tag.StartsWith("order-reminder-"));
    }
}
