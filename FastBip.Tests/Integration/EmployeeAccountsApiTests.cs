using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FastBip.Data;
using FastBip.DTOs.Auth;
using FastBip.DTOs.Order;
using FastBip.DTOs.Store;
using FastBip.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FastBip.Tests.Integration;

/// <summary>
/// Staff onboarding goes through the owner, not the public signup page: signup creates a
/// business owner (Client) with its own trial workspace, so a self-registered employee
/// could never be staff. These tests drive the real endpoint and then sign in as the new
/// employee to prove the account really is an Employee inside the owner's workspace.
/// </summary>
public sealed class EmployeeAccountsApiTests : IClassFixture<FastBipApiFactory>
{
    private const string OwnerPassword = "FastBipTest!2026";
    private const string EmployeePassword = "EmployeeTest!2026";

    private readonly FastBipApiFactory _factory;
    private readonly HttpClient _client;

    public EmployeeAccountsApiTests(FastBipApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task OwnerCreatedEmployee_SignsInAsStaffAndSeesOnlyTheAssignedStore()
    {
        var owner = await CreateOwnerWithStoreAsync();
        var email = NewEmail("staff");
        var tenantsBefore = await CountTenantsAsync();

        var created = await AddEmployeeAsync(owner, new AddStoreEmployeeDTO
        {
            Email = email,
            CreateAccount = true,
            FirstName = "Sam",
            LastName = "Shift",
            Password = EmployeePassword
        });

        Assert.Equal(HttpStatusCode.OK, created.StatusCode);

        var employee = await created.Content.ReadFromJsonAsync<EmployeeResponseDTO>();
        Assert.NotNull(employee);
        Assert.Equal("Employee", employee!.Role);
        Assert.Equal(email, employee.UserName);
        Assert.Equal(EmployeePassword, employee.TemporaryPassword);

        // The account belongs to the owner's workspace and carries the Employee role.
        using (var scope = _factory.CreateServiceScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();

            var row = await db.Users.SingleAsync(user => user.Email == email);
            Assert.Equal(owner.TenantId, row.TenantId);

            var roles = await userManager.GetRolesAsync(row);
            Assert.Contains("Employee", roles);
            Assert.DoesNotContain("Client", roles);

            // Onboarding staff must not spin up another workspace for them.
            Assert.Equal(tenantsBefore, await db.Tenants.CountAsync());
        }

        // The credentials the owner hands over actually sign in, as staff.
        var token = await LoginAsync(email, EmployeePassword);

        var stores = await GetWithTokenAsync("/api/Stores", token);
        Assert.Equal(HttpStatusCode.OK, stores.StatusCode);

        var visible = await stores.Content.ReadFromJsonAsync<List<StoreResponseDTO>>();
        Assert.NotNull(visible);
        Assert.Single(visible!);
        Assert.Equal(owner.StoreId, visible![0].Id);

        // Business management stays closed to staff.
        var createStore = new HttpRequestMessage(HttpMethod.Post, "/api/Stores")
        {
            Content = JsonContent.Create(new CreateStoreDTO { Name = "Sneaky" })
        };
        createStore.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var forbidden = await _client.SendAsync(createStore);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
    }

    [Fact]
    public async Task WithoutAPassword_TheApiGeneratesOneThatSignsIn()
    {
        var owner = await CreateOwnerWithStoreAsync();
        var email = NewEmail("generated");

        var created = await AddEmployeeAsync(owner, new AddStoreEmployeeDTO
        {
            Email = email,
            CreateAccount = true,
            FirstName = "Nina",
            LastName = "New",
            // No password: the API must generate one that satisfies the policy.
        });

        Assert.Equal(HttpStatusCode.OK, created.StatusCode);

        var employee = await created.Content.ReadFromJsonAsync<EmployeeResponseDTO>();
        Assert.NotNull(employee);
        Assert.False(string.IsNullOrWhiteSpace(employee!.TemporaryPassword));
        Assert.True(employee.TemporaryPassword!.Length >= 12);
        Assert.Contains(employee.TemporaryPassword, character => char.IsDigit(character));
        Assert.Contains(employee.TemporaryPassword, character => !char.IsLetterOrDigit(character));

        var token = await LoginAsync(email, employee.TemporaryPassword);
        Assert.False(string.IsNullOrWhiteSpace(token));
    }

    [Fact]
    public async Task EmailAlreadyInUse_IsRefusedWithAnActionableMessage()
    {
        var owner = await CreateOwnerWithStoreAsync();
        var email = NewEmail("duplicate");

        var first = await AddEmployeeAsync(owner, new AddStoreEmployeeDTO
        {
            Email = email,
            CreateAccount = true,
            FirstName = "Omar",
            LastName = "Once",
            Password = EmployeePassword
        });
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);

        var second = await AddEmployeeAsync(owner, new AddStoreEmployeeDTO
        {
            Email = email,
            CreateAccount = true,
            FirstName = "Omar",
            LastName = "Again",
            Password = EmployeePassword
        });

        Assert.Equal(HttpStatusCode.BadRequest, second.StatusCode);

        var problem = await second.Content.ReadFromJsonAsync<ProblemBody>();
        Assert.NotNull(problem);
        Assert.Contains("already uses that email", problem!.Message, StringComparison.OrdinalIgnoreCase);

        // The refused attempt did not create a second account.
        using var scope = _factory.CreateServiceScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.Equal(1, await db.Users.CountAsync(user => user.Email == email));
    }

    [Fact]
    public async Task TrialPlan_StopsAtThreeEmployees()
    {
        var owner = await CreateOwnerWithStoreAsync();

        // A trial workspace allows three staff members.
        for (var index = 0; index < 3; index++)
        {
            var ok = await AddEmployeeAsync(owner, new AddStoreEmployeeDTO
            {
                Email = NewEmail($"limit{index}"),
                CreateAccount = true,
                FirstName = $"Staff{index}",
                LastName = "Member",
                Password = EmployeePassword
            });
            Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        }

        var overflow = await AddEmployeeAsync(owner, new AddStoreEmployeeDTO
        {
            Email = NewEmail("limit3"),
            CreateAccount = true,
            FirstName = "One",
            LastName = "TooMany",
            Password = EmployeePassword
        });

        Assert.Equal(HttpStatusCode.BadRequest, overflow.StatusCode);

        var problem = await overflow.Content.ReadFromJsonAsync<ProblemBody>();
        Assert.NotNull(problem);
        Assert.Contains("3 employee", problem!.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Employees_GetSeparateNumberBlocks_AndCannotUseEachOthersNumbers()
    {
        var owner = await CreateOwnerWithStoreAsync();
        var firstEmail = NewEmail("first");
        var secondEmail = NewEmail("second");

        var firstResponse = await AddEmployeeAsync(owner, new AddStoreEmployeeDTO
        {
            Email = firstEmail,
            CreateAccount = true,
            FirstName = "First",
            LastName = "Employee",
            Password = EmployeePassword
        });
        Assert.Equal(HttpStatusCode.OK, firstResponse.StatusCode);
        var first = await firstResponse.Content.ReadFromJsonAsync<EmployeeResponseDTO>();
        Assert.NotNull(first);
        Assert.Equal(21, first!.OrderRangeStart);
        Assert.Equal(50, first.OrderRangeEnd);

        var secondResponse = await AddEmployeeAsync(owner, new AddStoreEmployeeDTO
        {
            Email = secondEmail,
            CreateAccount = true,
            FirstName = "Second",
            LastName = "Employee",
            Password = EmployeePassword
        });
        Assert.Equal(HttpStatusCode.OK, secondResponse.StatusCode);
        var second = await secondResponse.Content.ReadFromJsonAsync<EmployeeResponseDTO>();
        Assert.NotNull(second);
        Assert.Equal(51, second!.OrderRangeStart);
        Assert.Equal(80, second.OrderRangeEnd);

        var firstToken = await LoginAsync(firstEmail, EmployeePassword);
        var secondToken = await LoginAsync(secondEmail, EmployeePassword);

        var firstAvailableResponse = await GetWithTokenAsync(
            $"/api/orders/available?storeId={owner.StoreId}", firstToken);
        var firstAvailable = await firstAvailableResponse.Content
            .ReadFromJsonAsync<OrderNumberAvailabilityDTO>();
        Assert.NotNull(firstAvailable);
        var firstRange = Assert.Single(firstAvailable!.Ranges);
        Assert.Equal(21, firstRange.Start);
        Assert.Equal(50, firstRange.End);
        Assert.Contains(21, firstAvailable.Available);
        Assert.DoesNotContain(51, firstAvailable.Available);

        // Each employee can create an order in their own block, never in the other's.
        Assert.Equal(HttpStatusCode.OK, (await CreateOrderAsync(firstToken, owner.StoreId, "21")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await CreateOrderAsync(firstToken, owner.StoreId, "51")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await CreateOrderAsync(secondToken, owner.StoreId, "51")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await CreateOrderAsync(secondToken, owner.StoreId, "21")).StatusCode);
    }

    // ── helpers ──────────────────────────────────────────────────────

    private sealed record OwnerSession(string Token, Guid StoreId, Guid TenantId);

    private sealed record ProblemBody(string? Detail, string? Message);

    private async Task<OwnerSession> CreateOwnerWithStoreAsync()
    {
        var suffix = Guid.NewGuid().ToString("N")[..10];
        var username = $"owner{suffix}";
        var email = $"owner{suffix}@example.test";

        var register = await _client.PostAsJsonAsync("/api/Auth/register", new RegisterDTO
        {
            FirstName = "Owner",
            LastName = "Tester",
            Email = email,
            Username = username,
            Password = OwnerPassword,
            BusinessName = $"Workspace {suffix}"
        });
        Assert.Equal(HttpStatusCode.OK, register.StatusCode);

        var token = await LoginAsync(username, OwnerPassword);

        var createStore = new HttpRequestMessage(HttpMethod.Post, "/api/Stores")
        {
            Content = JsonContent.Create(new CreateStoreDTO { Name = "Counter" })
        };
        createStore.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var storeResponse = await _client.SendAsync(createStore);
        Assert.Equal(HttpStatusCode.Created, storeResponse.StatusCode);

        var store = await storeResponse.Content.ReadFromJsonAsync<StoreResponseDTO>();
        Assert.NotNull(store);

        return new OwnerSession(token, store!.Id, store.TenantId);
    }

    private Task<HttpResponseMessage> AddEmployeeAsync(OwnerSession owner, AddStoreEmployeeDTO dto)
    {
        var request = new HttpRequestMessage(
            HttpMethod.Post,
            $"/api/Stores/{owner.StoreId}/employees")
        {
            Content = JsonContent.Create(dto)
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", owner.Token);

        return _client.SendAsync(request);
    }

    private async Task<string> LoginAsync(string identifier, string password)
    {
        // Employees sign in with their email address, which the API also stores as the
        // username; the login endpoint accepts either identifier.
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

    private Task<HttpResponseMessage> GetWithTokenAsync(string path, string token)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        return _client.SendAsync(request);
    }

    private Task<HttpResponseMessage> CreateOrderAsync(string token, Guid storeId, string orderNumber)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/orders")
        {
            Content = JsonContent.Create(new CreateOrderDTO
            {
                StoreId = storeId,
                OrderNumber = orderNumber
            })
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        return _client.SendAsync(request);
    }

    private async Task<int> CountTenantsAsync()
    {
        using var scope = _factory.CreateServiceScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        return await db.Tenants.CountAsync();
    }

    private static string NewEmail(string prefix) =>
        $"{prefix}{Guid.NewGuid().ToString("N")[..10]}@example.test";
}
