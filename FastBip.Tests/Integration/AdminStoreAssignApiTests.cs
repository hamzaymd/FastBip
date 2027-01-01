using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FastBip.Data;
using FastBip.DTOs.Auth;
using FastBip.DTOs.Store;
using FastBip.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FastBip.Tests.Integration;

/// <summary>
/// Admin flow: move an existing user into a tenant, then assign that user to a
/// store through the store employees endpoint. Checks the role and the stores
/// the user sees afterwards.
/// </summary>
public sealed class AdminStoreAssignApiTests : IClassFixture<FastBipApiFactory>
{
    private const string Password = "FastBipTest!2026";

    private readonly FastBipApiFactory _factory;
    private readonly HttpClient _client;

    public AdminStoreAssignApiTests(FastBipApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task AdminAssignsExistingClientToStore_BecomesEmployeeAndSeesOnlyThatStore()
    {
        // Tenant with two stores: store A through the API, store B seeded in the DB
        // (a Trial workspace allows only one store).
        var owner = await RegisterAsync("owner");
        var storeA = await CreateStoreAsync(owner.Token, "Counter A");
        Guid storeB;

        using (var scope = _factory.CreateServiceScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            storeB = Guid.NewGuid();
            db.Stores.Add(new Store { Id = storeB, Name = "Counter B", TenantId = owner.TenantId });
            await db.SaveChangesAsync();
        }

        // The user starts as a Client with their own workspace (like a signup).
        var target = await RegisterAsync("target");

        // Admin: promote the helper account and move the user into the owner tenant.
        await MakeAdminAsync(owner.Email);
        var adminToken = await LoginAsync(owner.Email);

        var assign = await SendAsync(
            HttpMethod.Put,
            $"/api/Tenants/{owner.TenantId}/users/{target.UserId}",
            adminToken);
        Assert.Equal(HttpStatusCode.NoContent, assign.StatusCode);

        // Admin sees both stores of the tenant.
        var tenantStores = await GetWithTokenAsync($"/api/Tenants/{owner.TenantId}/stores", adminToken);
        Assert.Equal(HttpStatusCode.OK, tenantStores.StatusCode);
        var seenByAdmin = await tenantStores.Content.ReadFromJsonAsync<List<StoreResponseDTO>>();
        Assert.NotNull(seenByAdmin);
        Assert.Equal(2, seenByAdmin!.Count);

        // A Client-role member of the tenant sees every store of the tenant.
        var targetTokenBefore = await LoginAsync(target.Email);
        var storesBefore = await GetWithTokenAsync("/api/Stores", targetTokenBefore);
        var visibleBefore = await storesBefore.Content.ReadFromJsonAsync<List<StoreResponseDTO>>();
        Assert.Equal(2, visibleBefore!.Count);

        // Admin assigns the user to store A only, using the existing account.
        var link = await SendAsync(
            HttpMethod.Post,
            $"/api/Stores/{storeA}/employees",
            adminToken,
            new AddStoreEmployeeDTO { Email = target.Email });
        Assert.Equal(HttpStatusCode.OK, link.StatusCode);

        var linked = await link.Content.ReadFromJsonAsync<EmployeeResponseDTO>();
        Assert.NotNull(linked);
        Assert.Equal("Employee", linked!.Role);

        // The user is now an Employee and no longer a Client.
        using (var scope = _factory.CreateServiceScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            var row = await db.Users.SingleAsync(user => user.Email == target.Email);
            var roles = await userManager.GetRolesAsync(row);

            Assert.Contains("Employee", roles);
            Assert.DoesNotContain("Client", roles);
        }

        // The user sees only the assigned store.
        var targetToken = await LoginAsync(target.Email);
        var storesAfter = await GetWithTokenAsync("/api/Stores", targetToken);
        Assert.Equal(HttpStatusCode.OK, storesAfter.StatusCode);
        var visibleAfter = await storesAfter.Content.ReadFromJsonAsync<List<StoreResponseDTO>>();
        Assert.NotNull(visibleAfter);
        Assert.Single(visibleAfter!);
        Assert.Equal(storeA, visibleAfter![0].Id);
        Assert.DoesNotContain(visibleAfter, store => store.Id == storeB);

        // The user can take orders at the assigned store, and not at the other one.
        var available = await GetWithTokenAsync($"/api/Orders/available?storeId={storeA}", targetToken);
        Assert.Equal(HttpStatusCode.OK, available.StatusCode);

        var otherStore = await GetWithTokenAsync($"/api/Orders/available?storeId={storeB}", targetToken);
        Assert.True(
            otherStore.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.NotFound,
            $"Unexpected status for the unassigned store: {(int)otherStore.StatusCode}");
    }

    // ── helpers ──────────────────────────────────────────────────────

    private sealed record Session(string UserId, string Email, string Token, Guid TenantId);

    private async Task<Session> RegisterAsync(string prefix)
    {
        var suffix = Guid.NewGuid().ToString("N")[..10];
        var username = $"{prefix}{suffix}";
        var email = $"{prefix}{suffix}@example.test";

        var register = await _client.PostAsJsonAsync("/api/Auth/register", new RegisterDTO
        {
            FirstName = prefix,
            LastName = "Tester",
            Email = email,
            Username = username,
            Password = Password,
            BusinessName = $"Workspace {suffix}"
        });
        Assert.Equal(HttpStatusCode.OK, register.StatusCode);

        using var scope = _factory.CreateServiceScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var user = await db.Users.SingleAsync(row => row.Email == email);

        var token = await LoginAsync(username);
        return new Session(user.Id, email, token, user.TenantId!.Value);
    }

    private async Task MakeAdminAsync(string email)
    {
        using var scope = _factory.CreateServiceScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var user = await db.Users.SingleAsync(row => row.Email == email);

        Assert.True((await userManager.AddToRoleAsync(user, "Admin")).Succeeded);
    }

    private async Task<Guid> CreateStoreAsync(string token, string name)
    {
        var response = await SendAsync(HttpMethod.Post, "/api/Stores", token, new CreateStoreDTO { Name = name });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var store = await response.Content.ReadFromJsonAsync<StoreResponseDTO>();
        Assert.NotNull(store);
        return store!.Id;
    }

    private async Task<string> LoginAsync(string identifier)
    {
        var login = await _client.PostAsJsonAsync("/api/Auth/login", new
        {
            username = identifier,
            password = Password
        });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);

        var tokens = await login.Content.ReadFromJsonAsync<AuthTokensDTO>();
        Assert.NotNull(tokens);
        return tokens!.Token;
    }

    private Task<HttpResponseMessage> SendAsync(
        HttpMethod method,
        string path,
        string token,
        object? body = null)
    {
        var request = new HttpRequestMessage(method, path);
        if (body is not null) request.Content = JsonContent.Create(body);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return _client.SendAsync(request);
    }

    private Task<HttpResponseMessage> GetWithTokenAsync(string path, string token) =>
        SendAsync(HttpMethod.Get, path, token);
}
