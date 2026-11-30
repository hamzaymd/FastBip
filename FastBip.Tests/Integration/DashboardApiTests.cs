using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FastBip.Data;
using FastBip.DTOs.Auth;
using FastBip.DTOs.Dashboard;
using FastBip.DTOs.Order;
using FastBip.DTOs.Store;
using FastBip.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FastBip.Tests.Integration;

/// <summary>
/// The dashboard is the first screen a user sees, so its numbers must match the
/// order board exactly and must never widen a user's scope: staff only see the
/// stores they are assigned to.
/// </summary>
public sealed class DashboardApiTests : IClassFixture<FastBipApiFactory>
{
    private const string OwnerPassword = "FastBipTest!2026";
    private const string EmployeePassword = "EmployeeTest!2026";

    private readonly FastBipApiFactory _factory;
    private readonly HttpClient _client;

    public DashboardApiTests(FastBipApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Anonymous_IsRejected()
    {
        var response = await _client.GetAsync("/api/dashboard/summary");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Owner_GetsCountsPrepTimeAndStoreBreakdown()
    {
        var owner = await CreateOwnerAsync();
        var firstStore = await CreateStoreAsync(owner.Token, "Counter");
        // A trial workspace allows one store; these tests need two.
        await GrantProPlanAsync(firstStore.TenantId);
        var secondStore = await CreateStoreAsync(owner.Token, "Terrace");

        var ready = await CreateOrderAsync(owner.Token, firstStore.Id, "1");
        var pending = await CreateOrderAsync(owner.Token, firstStore.Id, "2");
        var elsewhere = await CreateOrderAsync(owner.Token, secondStore.Id, "1");

        await PatchAsync($"/api/orders/{ready.Id}/ready", owner.Token);
        await PatchAsync($"/api/orders/{ready.Id}/complete", owner.Token);

        var summary = await GetSummaryAsync(owner.Token);

        Assert.True(summary.OrdersInWindow >= 3);
        Assert.True(summary.OpenNow >= 2); // the pending one plus the other store's
        Assert.Equal(1, summary.CompletedInWindow);
        Assert.Equal(0, summary.ReadyNow);
        Assert.NotNull(summary.AveragePrepMinutes);

        // Two stores, both represented, and the totals add up to the window.
        Assert.Equal(2, summary.Stores.Count);
        Assert.Contains(summary.Stores, store => store.StoreId == firstStore.Id && store.Completed == 1);
        Assert.Contains(summary.Stores, store => store.StoreId == secondStore.Id && store.Open == 1);
        Assert.Equal(summary.OrdersInWindow, summary.Stores.Sum(store => store.OrdersInWindow));

        // Status slices always carry every status, including the empty ones.
        Assert.Equal(5, summary.ByStatus.Count);
        Assert.Equal(12, summary.ByHour.Count);

        // The live queue only lists work that still needs doing, oldest first.
        Assert.DoesNotContain(summary.ActiveOrders, order => order.Id == ready.Id);
        Assert.Contains(summary.ActiveOrders, order => order.Id == pending.Id);
        Assert.Contains(summary.ActiveOrders, order => order.Id == elsewhere.Id);
    }

    [Fact]
    public async Task Employee_OnlySeesTheStoreTheyAreAssignedTo()
    {
        var owner = await CreateOwnerAsync();
        var assigned = await CreateStoreAsync(owner.Token, "Counter");
        await GrantProPlanAsync(assigned.TenantId);
        var other = await CreateStoreAsync(owner.Token, "Back office");

        await CreateOrderAsync(owner.Token, assigned.Id, "1");
        await CreateOrderAsync(owner.Token, other.Id, "1");

        var email = $"staff{Guid.NewGuid().ToString("N")[..8]}@example.test";

        var add = new HttpRequestMessage(HttpMethod.Post, $"/api/Stores/{assigned.Id}/employees")
        {
            Content = JsonContent.Create(new AddStoreEmployeeDTO
            {
                Email = email,
                CreateAccount = true,
                FirstName = "Sam",
                LastName = "Shift",
                Password = EmployeePassword
            })
        };
        add.Headers.Authorization = new AuthenticationHeaderValue("Bearer", owner.Token);
        Assert.Equal(HttpStatusCode.OK, (await _client.SendAsync(add)).StatusCode);

        var employeeToken = await LoginAsync(email, EmployeePassword);
        var summary = await GetSummaryAsync(employeeToken);

        Assert.Equal("My stores", summary.Scope);
        Assert.Single(summary.Stores);
        Assert.Equal(assigned.Id, summary.Stores[0].StoreId);
        Assert.Equal(1, summary.OrdersInWindow);
        Assert.All(summary.ActiveOrders, order => Assert.Equal(assigned.Id, order.StoreId));
    }

    [Fact]
    public async Task Order_RecordsTheAccountThatTookIt()
    {
        var owner = await CreateOwnerAsync();
        var store = await CreateStoreAsync(owner.Token, "Counter");

        var created = await CreateOrderAsync(owner.Token, store.Id, "7");

        // The owner registered as "Owner Tester" and the API stores the full name.
        Assert.False(string.IsNullOrWhiteSpace(created.TakenByName));
        Assert.False(string.IsNullOrWhiteSpace(created.TakenByUserId));

        // Both the order board and the dashboard show who is accountable.
        var summary = await GetSummaryAsync(owner.Token);
        var queued = Assert.Single(summary.ActiveOrders, order => order.Id == created.Id);
        Assert.Equal(created.TakenByName, queued.TakenByName);
    }

    // ── helpers ──────────────────────────────────────────────────────

    private sealed record Session(string Token);

    private async Task<Session> CreateOwnerAsync()
    {
        var suffix = Guid.NewGuid().ToString("N")[..10];
        var username = $"owner{suffix}";

        var register = await _client.PostAsJsonAsync("/api/Auth/register", new RegisterDTO
        {
            FirstName = "Owner",
            LastName = "Tester",
            Email = $"{username}@example.test",
            Username = username,
            Password = OwnerPassword,
            BusinessName = $"Workspace {suffix}"
        });
        Assert.Equal(HttpStatusCode.OK, register.StatusCode);

        return new Session(await LoginAsync(username, OwnerPassword));
    }

    private async Task GrantProPlanAsync(Guid tenantId)
    {
        using var scope = _factory.CreateServiceScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var tenant = await db.Tenants.SingleAsync(item => item.Id == tenantId);
        tenant.Plan = TenantPlan.Pro;

        await db.SaveChangesAsync();
    }

    private async Task<string> LoginAsync(string identifier, string password)
    {
        var login = await _client.PostAsJsonAsync("/api/Auth/login", new
        {
            username = identifier,
            password
        });

        Assert.Equal(HttpStatusCode.OK, login.StatusCode);

        var tokens = await login.Content.ReadFromJsonAsync<AuthTokensDTO>();
        Assert.NotNull(tokens);

        return tokens!.Token;
    }

    private async Task<StoreResponseDTO> CreateStoreAsync(string token, string name)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/Stores")
        {
            Content = JsonContent.Create(new CreateStoreDTO { Name = name })
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var response = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var store = await response.Content.ReadFromJsonAsync<StoreResponseDTO>();
        Assert.NotNull(store);

        return store!;
    }

    private async Task<OrderResponseDTO> CreateOrderAsync(string token, Guid storeId, string number)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/orders")
        {
            Content = JsonContent.Create(new CreateOrderDTO { StoreId = storeId, OrderNumber = number })
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var response = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var order = await response.Content.ReadFromJsonAsync<OrderResponseDTO>();
        Assert.NotNull(order);

        return order!;
    }

    private async Task PatchAsync(string path, string token)
    {
        var request = new HttpRequestMessage(HttpMethod.Patch, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var response = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private async Task<DashboardSummaryDTO> GetSummaryAsync(string token)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/dashboard/summary");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var response = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var summary = await response.Content.ReadFromJsonAsync<DashboardSummaryDTO>();
        Assert.NotNull(summary);

        return summary!;
    }
}
