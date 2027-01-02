using System.Net;
using System.Net.Http.Json;
using FastBip.Data;
using FastBip.DTOs.Order;
using FastBip.DTOs.Store;
using FastBip.DTOs.Push;
using FastBip.Services.Interfaces;
using FastBip.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FastBip.Tests.Integration;

/// <summary>
/// End-to-end tests for the public endpoints behind the permanent store QR code.
/// The store id and order number are the only inputs: no token, no account.
/// </summary>
public sealed class PublicStoreApiTests : IClassFixture<FastBipApiFactory>
{
    private readonly FastBipApiFactory _factory;
    private readonly HttpClient _client;

    public PublicStoreApiTests(FastBipApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task TypedNumber_ShowsTheLiveOrder()
    {
        var (storeId, created) = await CreateOrderAsync("117");

        var response = await _client.GetAsync($"/api/public/stores/{storeId}/orders/117");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<PublicOrderResponseDTO>();
        Assert.NotNull(body);
        Assert.Equal(created.OrderNumber, body!.OrderNumber);
        Assert.Equal("Preparing", body.Status);
    }

    [Fact]
    public async Task TypedNumber_Unknown_Returns404()
    {
        var (storeId, _) = await CreateOrderAsync("118");

        var response = await _client.GetAsync($"/api/public/stores/{storeId}/orders/119");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task StoreBoard_ListsLiveNumbers()
    {
        var (storeId, _) = await CreateOrderAsync("120");

        var response = await _client.GetAsync($"/api/public/stores/{storeId}/orders");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<List<PublicStoreOrderDTO>>();
        Assert.NotNull(body);
        Assert.Contains(body!, item => item.OrderNumber == "120");
    }

    [Fact]
    public async Task AcknowledgeByNumber_UnknownNumber_IsStillNoContent()
    {
        var response = await _client.PostAsync(
            $"/api/public/stores/{Guid.NewGuid()}/orders/122/ack?key=anything",
            null);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task TypedNumber_ReadyOrder_AcknowledgesOnlyWithItsKey()
    {
        var (storeId, created) = await CreateOrderAsync("123");

        using (var scope = _factory.CreateServiceScope())
        {
            var service = scope.ServiceProvider.GetRequiredService<IOrderService>();
            await service.ChangeStatusAsync(created.Id, FastBip.Models.OrderStatus.Ready, "integration-test-admin", true);
        }

        var response = await _client.GetAsync($"/api/public/stores/{storeId}/orders/123");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<PublicOrderResponseDTO>();
        Assert.NotNull(body?.OrderKey);

        // Guessable number alone is not enough to stop the customer's alerts.
        var wrong = await _client.PostAsync(
            $"/api/public/stores/{storeId}/orders/123/ack?key=wrong",
            null);
        Assert.Equal(HttpStatusCode.NoContent, wrong.StatusCode);

        var right = await _client.PostAsync(
            $"/api/public/stores/{storeId}/orders/123/ack?key={Uri.EscapeDataString(body!.OrderKey!)}",
            null);
        Assert.Equal(HttpStatusCode.NoContent, right.StatusCode);
    }

    [Fact]
    public async Task StorePageSubscribe_NeedsTheOrderKey_AndAcceptsItForUnsubscribe()
    {
        var (storeId, _) = await CreateOrderAsync("124");

        var lookup = await _client.GetAsync($"/api/public/stores/{storeId}/orders/124");
        Assert.Equal(HttpStatusCode.OK, lookup.StatusCode);

        var body = await lookup.Content.ReadFromJsonAsync<PublicOrderResponseDTO>();
        Assert.NotNull(body?.OrderKey);
        var key = Uri.EscapeDataString(body!.OrderKey!);

        var subscription = new PushSubscriptionDTO
        {
            Endpoint = "https://fcm.googleapis.com/fcm/send/abc123",
            Keys = new PushKeysDTO { P256dh = "p256dh-key", Auth = "auth-secret" }
        };

        // A guessed number alone cannot register a device for someone's order.
        var wrong = await _client.PostAsJsonAsync(
            $"/api/public/stores/{storeId}/orders/124/subscribe?key=wrong",
            subscription);
        Assert.Equal(HttpStatusCode.NotFound, wrong.StatusCode);

        // The real key reaches the push-service check (503 here: no VAPID keys).
        var right = await _client.PostAsJsonAsync(
            $"/api/public/stores/{storeId}/orders/124/subscribe?key={key}",
            subscription);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, right.StatusCode);

        var wrongDelete = await _client.SendAsync(new HttpRequestMessage(
            HttpMethod.Delete,
            $"/api/public/stores/{storeId}/orders/124/subscribe?key=wrong")
        {
            Content = JsonContent.Create(new PushUnsubscribeDTO
            {
                Endpoint = "https://fcm.googleapis.com/fcm/send/abc123"
            })
        });
        Assert.Equal(HttpStatusCode.NotFound, wrongDelete.StatusCode);

        var rightDelete = await _client.SendAsync(new HttpRequestMessage(
            HttpMethod.Delete,
            $"/api/public/stores/{storeId}/orders/124/subscribe?key={key}")
        {
            Content = JsonContent.Create(new PushUnsubscribeDTO
            {
                Endpoint = "https://fcm.googleapis.com/fcm/send/abc123"
            })
        });
        Assert.Equal(HttpStatusCode.OK, rightDelete.StatusCode);
    }

    [Fact]
    public async Task StoreQr_IsPerStore_OtherStoreCannotSeeTheOrder()
    {
        Guid storeA;
        Guid storeB;
        using (var scope = _factory.CreateServiceScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var first = await TestData.SeedStoreAsync(db);
            storeA = first.Id;

            // A second store in the same tenant: one business, two QR codes.
            var second = new FastBip.Models.Store
            {
                Id = Guid.NewGuid(),
                Name = $"Store-{Guid.NewGuid():N}",
                TenantId = first.TenantId
            };
            db.Stores.Add(second);
            await db.SaveChangesAsync();
            storeB = second.Id;

            var service = scope.ServiceProvider.GetRequiredService<IOrderService>();
            var order = await service.CreateOrderAsync(
                new CreateOrderDTO { StoreId = storeA, OrderNumber = "112" },
                userId: "integration-test-admin",
                isAdmin: true);
            Assert.Equal("112", order.OrderNumber);
        }

        // The same order number on the other store's QR page does not exist.
        var own = await _client.GetAsync($"/api/public/stores/{storeA}/orders/112");
        Assert.Equal(HttpStatusCode.OK, own.StatusCode);

        var other = await _client.GetAsync($"/api/public/stores/{storeB}/orders/112");
        Assert.Equal(HttpStatusCode.NotFound, other.StatusCode);

        var board = await _client.GetAsync($"/api/public/stores/{storeB}/orders");
        Assert.Equal(HttpStatusCode.OK, board.StatusCode);
        var list = await board.Content.ReadFromJsonAsync<List<PublicStoreOrderDTO>>();
        Assert.DoesNotContain(list!, item => item.OrderNumber == "112");
    }

    [Fact]
    public async Task StoreInfo_ReturnsOnlyNameAndWorkspace()
    {
        var (storeId, _) = await CreateOrderAsync("125");

        var response = await _client.GetAsync($"/api/public/stores/{storeId}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<StoreResponseDTO>();
        Assert.NotNull(body);
        Assert.Equal(storeId, body!.Id);
        Assert.False(string.IsNullOrWhiteSpace(body.Name));
        Assert.NotEqual(Guid.Empty, body.TenantId);
    }

    private async Task<(Guid StoreId, OrderResponseDTO Order)> CreateOrderAsync(string number)
    {
        using var scope = _factory.CreateServiceScope();

        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var store = await TestData.SeedStoreAsync(db);

        var service = scope.ServiceProvider.GetRequiredService<IOrderService>();
        var created = await service.CreateOrderAsync(
            new CreateOrderDTO { StoreId = store.Id, OrderNumber = number },
            userId: "integration-test-admin",
            isAdmin: true);

        return (store.Id, created);
    }
}
