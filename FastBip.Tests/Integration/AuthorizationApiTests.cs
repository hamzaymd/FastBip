using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FastBip.Data;
using FastBip.DTOs.Auth;
using FastBip.DTOs.Order;
using FastBip.DTOs.Store;
using FastBip.DTOs.Tenant;
using FastBip.DTOs.Users;
using FastBip.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FastBip.Tests.Integration;

/// <summary>
/// Access-control regression tests: one workspace must never reach another
/// workspace's stores, employees or orders, staff only reach assigned stores,
/// platform-admin routes stay closed to business accounts, and a role change
/// takes effect immediately instead of keeping the old claim until expiry.
/// </summary>
public sealed class AuthorizationApiTests : IClassFixture<FastBipApiFactory>
{
    private const string Password = "FastBipTest!2026";
    private const string EmployeePassword = "EmployeeTest!2026";

    private readonly FastBipApiFactory _factory;
    private readonly HttpClient _client;

    public AuthorizationApiTests(FastBipApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task OtherWorkspace_CannotReadOrChangeStoreOrders()
    {
        var ownerA = await CreateOwnerWithStoreAsync();
        var storeA = ownerA.StoreId;
        var orderA = await CreateOrderAsync(ownerA.Token, storeA, "105");

        var ownerB = await CreateOwnerWithStoreAsync();

        // Store, employees, orders and order state all surface as 404 so a caller
        // cannot even probe whether the id exists in another workspace.
        Assert.Equal(HttpStatusCode.NotFound,
            (await SendAsync(HttpMethod.Get, $"/api/Stores/{storeA}", ownerB.Token)).StatusCode);

        Assert.Equal(HttpStatusCode.NotFound,
            (await SendAsync(HttpMethod.Get, $"/api/Stores/{storeA}/employees", ownerB.Token)).StatusCode);

        Assert.Equal(HttpStatusCode.NotFound,
            (await SendAsync(HttpMethod.Get, $"/api/orders?storeId={storeA}", ownerB.Token)).StatusCode);

        Assert.Equal(HttpStatusCode.NotFound,
            (await SendAsync(HttpMethod.Get, $"/api/orders/available?storeId={storeA}", ownerB.Token)).StatusCode);

        Assert.Equal(HttpStatusCode.NotFound,
            (await SendAsync(HttpMethod.Patch, $"/api/orders/{orderA.Id}/ready", ownerB.Token)).StatusCode);

        Assert.Equal(HttpStatusCode.NotFound,
            (await SendAsync(HttpMethod.Delete, $"/api/Stores/{storeA}", ownerB.Token)).StatusCode);

        var createOrder = new HttpRequestMessage(HttpMethod.Post, "/api/orders")
        {
            Content = JsonContent.Create(new CreateOrderDTO { StoreId = storeA, OrderNumber = "106" })
        };
        createOrder.Headers.Authorization = new AuthenticationHeaderValue("Bearer", ownerB.Token);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.SendAsync(createOrder)).StatusCode);

        // The order in workspace A was not touched by any of the attempts.
        var publicOrder = await _client.GetAsync($"/api/public/orders/{orderA.Token}");
        Assert.Equal(HttpStatusCode.OK, publicOrder.StatusCode);
        var body = await publicOrder.Content.ReadFromJsonAsync<PublicOrderResponseDTO>();
        Assert.Equal("Pending", body!.Status);

        // Workspace B's dashboard sees none of workspace A's stores or orders.
        var summary = await GetAsync<FastBip.DTOs.Dashboard.DashboardSummaryDTO>(
            "/api/dashboard/summary", ownerB.Token);
        Assert.DoesNotContain(summary.Stores, store => store.StoreId == storeA);
        Assert.Equal(0, summary.OrdersInWindow);
    }

    [Fact]
    public async Task StoresOfOneTenant_HaveSeparateOrders()
    {
        var owner = await CreateOwnerWithStoreAsync();
        await GrantProPlanAsync(owner.TenantId);
        var storeA = owner.StoreId;
        var storeB = await CreateStoreAsync(owner.Token, "Second");

        // One tenant, two stores, two separate queues.
        var orderA = await CreateOrderAsync(owner.Token, storeA, "108");
        var orderB = await CreateOrderAsync(owner.Token, storeB.Id, "109");

        var listA = await GetAsync<List<OrderListItemDTO>>(
            $"/api/orders?storeId={storeA}", owner.Token);
        var listB = await GetAsync<List<OrderListItemDTO>>(
            $"/api/orders?storeId={storeB.Id}", owner.Token);
        Assert.Contains(listA, item => item.Id == orderA.Id);
        Assert.DoesNotContain(listA, item => item.Id == orderB.Id);
        Assert.Contains(listB, item => item.Id == orderB.Id);
        Assert.DoesNotContain(listB, item => item.Id == orderA.Id);

        // Each store keeps its own free numbers: 109 is taken at B, not at A.
        var availableA = await GetAsync<List<int>>(
            $"/api/orders/available?storeId={storeA}", owner.Token);
        var availableB = await GetAsync<List<int>>(
            $"/api/orders/available?storeId={storeB.Id}", owner.Token);
        Assert.Contains(109, availableA);
        Assert.DoesNotContain(108, availableA);
        Assert.DoesNotContain(109, availableB);
        Assert.Contains(108, availableB);

        // Store A's QR shows only its own order 8, and its order 9 is not there.
        var shownA = await _client.GetAsync($"/api/public/stores/{storeA}/orders/108");
        Assert.Equal(HttpStatusCode.OK, shownA.StatusCode);
        var body = await shownA.Content.ReadFromJsonAsync<PublicOrderResponseDTO>();
        Assert.Equal(orderA.OrderNumber, body!.OrderNumber);
        Assert.Equal(HttpStatusCode.NotFound,
            (await _client.GetAsync($"/api/public/stores/{storeA}/orders/109")).StatusCode);
        Assert.Equal("109", orderB.OrderNumber);
    }

    [Fact]
    public async Task Employee_CannotReachAnUnassignedStore()
    {
        var owner = await CreateOwnerWithStoreAsync();
        await GrantProPlanAsync(owner.TenantId);

        // The owner already has "Counter"; add a second store to test scoping.
        var assigned = new StoreResponseDTO { Id = owner.StoreId, TenantId = owner.TenantId };
        var unassigned = await CreateStoreAsync(owner.Token, "Terrace");

        var email = NewEmail("staff");
        var add = new HttpRequestMessage(
            HttpMethod.Post, $"/api/Stores/{assigned.Id}/employees")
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

        // Staff only list their stores; store detail and employee lists are for owners.
        Assert.Equal(HttpStatusCode.OK,
            (await SendAsync(HttpMethod.Get, "/api/Stores", employeeToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await SendAsync(HttpMethod.Get, $"/api/Stores/{assigned.Id}", employeeToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await SendAsync(HttpMethod.Get, $"/api/Stores/{assigned.Id}/employees", employeeToken)).StatusCode);

        // The order pad still hides the unassigned store's orders.
        Assert.Equal(HttpStatusCode.NotFound,
            (await SendAsync(HttpMethod.Get, $"/api/orders?storeId={unassigned.Id}", employeeToken)).StatusCode);
    }

    [Fact]
    public async Task Employee_CanOnlyUseOrderPadEndpoints()
    {
        var owner = await CreateOwnerWithStoreAsync();
        var email = NewEmail("staff");

        var add = new HttpRequestMessage(
            HttpMethod.Post, $"/api/Stores/{owner.StoreId}/employees")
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

        // Every page outside the order pad is closed to staff tokens.
        Assert.Equal(HttpStatusCode.Forbidden,
            (await SendAsync(HttpMethod.Get, "/api/dashboard/summary", employeeToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await SendAsync(HttpMethod.Get, $"/api/Stores/{owner.StoreId}", employeeToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await SendAsync(HttpMethod.Get, $"/api/Stores/{owner.StoreId}/employees", employeeToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await SendAsync(HttpMethod.Get, "/api/Tenants/mine", employeeToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await SendAsync(HttpMethod.Get, "/api/User/getUsers", employeeToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await SendAsync(HttpMethod.Get, $"/api/User/{owner.UserId}", employeeToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await SendAsync(HttpMethod.Post, "/api/push/test", employeeToken)).StatusCode);

        // Staff get no notifications: no push status and no device registration.
        Assert.Equal(HttpStatusCode.Forbidden,
            (await SendAsync(HttpMethod.Get, "/api/push/status", employeeToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await SendAsync(HttpMethod.Post, "/api/push/subscribe", employeeToken)).StatusCode);

        var updateProfile = new HttpRequestMessage(HttpMethod.Put, "/api/User/updateProfile")
        {
            Content = JsonContent.Create(new UpdateProfileDTO
            {
                FirstName = "Sam",
                LastName = "Shift"
            })
        };
        updateProfile.Headers.Authorization = new AuthenticationHeaderValue("Bearer", employeeToken);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(updateProfile)).StatusCode);

        var createTenant = new HttpRequestMessage(HttpMethod.Post, "/api/Tenants/self")
        {
            Content = JsonContent.Create(new AddTenantDTO { Name = "Sneaky" })
        };
        createTenant.Headers.Authorization = new AuthenticationHeaderValue("Bearer", employeeToken);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(createTenant)).StatusCode);

        // Everything the Orders page needs still works.
        var stores = await GetAsync<List<StoreResponseDTO>>("/api/Stores", employeeToken);
        Assert.Contains(stores, store => store.Id == owner.StoreId);

        Assert.Equal(HttpStatusCode.OK,
            (await SendAsync(HttpMethod.Get, $"/api/orders?storeId={owner.StoreId}", employeeToken)).StatusCode);
        Assert.Equal(HttpStatusCode.OK,
            (await SendAsync(HttpMethod.Get, $"/api/orders/available?storeId={owner.StoreId}", employeeToken)).StatusCode);

        var order = await CreateOrderAsync(employeeToken, owner.StoreId, "101");
        Assert.Equal(HttpStatusCode.OK,
            (await SendAsync(HttpMethod.Patch, $"/api/orders/{order.Id}/preparing", employeeToken)).StatusCode);
        Assert.Equal(HttpStatusCode.OK,
            (await SendAsync(HttpMethod.Patch, $"/api/orders/{order.Id}/ready", employeeToken)).StatusCode);
        Assert.Equal(HttpStatusCode.OK,
            (await SendAsync(HttpMethod.Patch, $"/api/orders/{order.Id}/complete", employeeToken)).StatusCode);

        // The password window on the Orders page uses this endpoint.
        var changePassword = new HttpRequestMessage(HttpMethod.Put, "/api/User/changePassword")
        {
            Content = JsonContent.Create(new ChangePasswordDTO
            {
                CurrentPassword = EmployeePassword,
                NewPassword = "EmployeeNew!2026",
                ConfirmNewPassword = "EmployeeNew!2026"
            })
        };
        changePassword.Headers.Authorization = new AuthenticationHeaderValue("Bearer", employeeToken);
        Assert.Equal(HttpStatusCode.OK, (await _client.SendAsync(changePassword)).StatusCode);
    }

    [Fact]
    public async Task Client_CannotCallAdminEndpoints()
    {
        var owner = await CreateOwnerWithStoreAsync();
        var other = await CreateOwnerWithStoreAsync();

        Assert.Equal(HttpStatusCode.Forbidden,
            (await SendAsync(HttpMethod.Get, "/api/User/getUsers", owner.Token)).StatusCode);

        Assert.Equal(HttpStatusCode.Forbidden,
            (await SendAsync(HttpMethod.Get, "/api/Tenants", owner.Token)).StatusCode);

        var role = new HttpRequestMessage(HttpMethod.Put, $"/api/User/{other.UserId}/role")
        {
            Content = JsonContent.Create(new ChangeUserRoleDTO { Role = "Admin" })
        };
        role.Headers.Authorization = new AuthenticationHeaderValue("Bearer", owner.Token);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(role)).StatusCode);

        Assert.Equal(HttpStatusCode.Forbidden,
            (await SendAsync(HttpMethod.Put, $"/api/User/deactivate/{other.UserId}", owner.Token)).StatusCode);

        Assert.Equal(HttpStatusCode.Forbidden,
            (await SendAsync(HttpMethod.Delete, $"/api/User/{other.UserId}", owner.Token)).StatusCode);
    }

    [Fact]
    public async Task RoleChange_InvalidatesExistingAccessToken()
    {
        // A platform admin changes another account's role.
        var admin = await CreateOwnerWithStoreAsync();
        await GrantRoleAsync(admin.UserId, "Admin");
        var adminToken = await LoginAsync(admin.Email, Password);

        var target = await CreateOwnerWithStoreAsync();
        var targetTokens = await LoginTokensAsync(target.Email, Password);

        // The old token works before the role change.
        Assert.Equal(HttpStatusCode.OK,
            (await SendAsync(HttpMethod.Get, "/api/Stores", targetTokens.Token)).StatusCode);

        var change = new HttpRequestMessage(
            HttpMethod.Put, $"/api/User/{target.UserId}/role")
        {
            Content = JsonContent.Create(new ChangeUserRoleDTO { Role = "Employee" })
        };
        change.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
        Assert.Equal(HttpStatusCode.OK, (await _client.SendAsync(change)).StatusCode);

        // The token issued with the old role is rejected on its next request.
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await SendAsync(HttpMethod.Get, "/api/Stores", targetTokens.Token)).StatusCode);

        // Refreshing mints a token with the new role, so the user is not locked out.
        var refresh = await _client.PostAsJsonAsync(
            "/api/Auth/refresh", new { refreshToken = targetTokens.RefreshToken });
        Assert.Equal(HttpStatusCode.OK, refresh.StatusCode);

        var refreshed = await refresh.Content.ReadFromJsonAsync<AuthTokensDTO>();
        Assert.Equal(HttpStatusCode.OK,
            (await SendAsync(HttpMethod.Get, "/api/Stores", refreshed!.Token)).StatusCode);
    }

    [Fact]
    public async Task DuplicateStoreName_ReturnsBadRequest()
    {
        var owner = await CreateOwnerWithStoreAsync();
        await GrantProPlanAsync(owner.TenantId);

        var duplicate = new HttpRequestMessage(HttpMethod.Post, "/api/Stores")
        {
            Content = JsonContent.Create(new CreateStoreDTO { Name = "Counter" })
        };
        duplicate.Headers.Authorization = new AuthenticationHeaderValue("Bearer", owner.Token);

        var response = await _client.SendAsync(duplicate);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("already exists", await response.Content.ReadAsStringAsync(),
            StringComparison.OrdinalIgnoreCase);
    }

    // ── helpers ──────────────────────────────────────────────────────

    private sealed record OwnerSession(string UserId, string Email, string Token, Guid StoreId, Guid TenantId);

    private async Task<OwnerSession> CreateOwnerWithStoreAsync()
    {
        var suffix = Guid.NewGuid().ToString("N")[..10];
        var username = $"owner{suffix}";
        var email = $"{username}@example.test";

        var register = await _client.PostAsJsonAsync("/api/Auth/register", new RegisterDTO
        {
            FirstName = "Owner",
            LastName = "Tester",
            Email = email,
            Username = username,
            Password = Password,
            BusinessName = $"Workspace {suffix}"
        });
        Assert.Equal(HttpStatusCode.OK, register.StatusCode);

        string userId;
        using (var scope = _factory.CreateServiceScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            userId = (await db.Users.SingleAsync(user => user.Email == email)).Id;
        }

        var token = await LoginAsync(username, Password);
        var store = await CreateStoreAsync(token, "Counter");

        return new OwnerSession(userId, email, token, store.Id, store.TenantId);
    }

    private async Task<string> LoginAsync(string identifier, string password) =>
        (await LoginTokensAsync(identifier, password)).Token;

    private async Task<AuthTokensDTO> LoginTokensAsync(string identifier, string password)
    {
        var login = await _client.PostAsJsonAsync("/api/Auth/login", new
        {
            username = identifier,
            password
        });

        Assert.Equal(HttpStatusCode.OK, login.StatusCode);

        var tokens = await login.Content.ReadFromJsonAsync<AuthTokensDTO>();
        Assert.NotNull(tokens);

        return tokens!;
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

    private sealed record CreatedOrder(Guid Id, string Token, string OrderNumber);

    private async Task<CreatedOrder> CreateOrderAsync(string token, Guid storeId, string number)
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

        return new CreatedOrder(order!.Id, order.CustomerUrl.Split('/').Last(), order.OrderNumber);
    }

    private Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, string token)
    {
        var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return _client.SendAsync(request);
    }

    private async Task<T> GetAsync<T>(string path, string token)
    {
        var response = await SendAsync(HttpMethod.Get, path, token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }

    private async Task GrantProPlanAsync(Guid tenantId)
    {
        using var scope = _factory.CreateServiceScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var tenant = await db.Tenants.SingleAsync(item => item.Id == tenantId);
        tenant.Plan = TenantPlan.Pro;

        await db.SaveChangesAsync();
    }

    private async Task GrantRoleAsync(string userId, string role)
    {
        using var scope = _factory.CreateServiceScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();

        var user = await db.Users.SingleAsync(item => item.Id == userId);
        var added = await userManager.AddToRoleAsync(user, role);
        Assert.True(added.Succeeded);
    }

    private static string NewEmail(string prefix) =>
        $"{prefix}{Guid.NewGuid().ToString("N")[..10]}@example.test";
}
