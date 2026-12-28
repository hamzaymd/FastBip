using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FastBip.Data;
using FastBip.DTOs.Auth;
using FastBip.DTOs.Users;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FastBip.Tests.Integration;

/// <summary>
/// Admin user management: create, edit, deactivate, reactivate and delete.
/// </summary>
public sealed class AdminUserCrudApiTests : IClassFixture<FastBipApiFactory>
{
    private const string Password = "FastBipTest!2026";
    private const string NewPassword = "CreatedUser!2026";

    private readonly FastBipApiFactory _factory;
    private readonly HttpClient _client;

    public AdminUserCrudApiTests(FastBipApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Admin_CreateUpdateDeactivateReactivateDelete_User()
    {
        var admin = await RegisterAsync();
        string adminId;
        Guid tenantId;

        using (var scope = _factory.CreateServiceScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<FastBip.Models.AppUser>>();
            var user = await db.Users.SingleAsync(row => row.Email == admin.Email);
            adminId = user.Id;
            tenantId = user.TenantId!.Value;

            Assert.True((await userManager.AddToRoleAsync(user, "Admin")).Succeeded);
        }

        var adminToken = await LoginAsync(admin.Email, Password);
        var adminAuth = new AuthenticationHeaderValue("Bearer", adminToken.Token);

        // Create: a new Client account in the admin's business.
        var create = new HttpRequestMessage(HttpMethod.Post, "/api/User")
        {
            Content = JsonContent.Create(new CreateUserDTO
            {
                FirstName = "New",
                LastName = "Person",
                Email = "new.person@user.crud",
                Username = "new.person.user",
                Password = NewPassword,
                Role = "Client",
                TenantId = tenantId
            })
        };
        create.Headers.Authorization = adminAuth;
        var created = await _client.SendAsync(create);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);

        var user1 = await created.Content.ReadFromJsonAsync<UserResponseDTO>();
        Assert.NotNull(user1);
        Assert.Equal(tenantId, user1!.TenantId);
        Assert.NotEqual(adminId, user1.Id);

        // The new account can sign in, and the "new user" token is a real session.
        var ownTokens = await LoginAsync("new.person@user.crud", NewPassword);
        Assert.False(string.IsNullOrWhiteSpace(ownTokens.Token));

        // A Client cannot call the admin endpoints.
        Assert.Equal(HttpStatusCode.Forbidden,
            (await SendAsync(HttpMethod.Post, "/api/User", ownTokens.Token,
                new CreateUserDTO
                {
                    FirstName = "x", LastName = "y", Email = "x@x.crud", Username = "xy",
                    Password = NewPassword, Role = "Admin"
                })).StatusCode);

        // Edit: profile, role and a business move.
        var edit = new HttpRequestMessage(HttpMethod.Put, $"/api/User/{user1.Id}/updateProfile")
        {
            Content = JsonContent.Create(new UpdateProfileDTO
            {
                FirstName = "Renamed",
                LastName = "Person",
                Email = "renamed.person@user.crud"
            })
        };
        edit.Headers.Authorization = adminAuth;
        Assert.Equal(HttpStatusCode.OK, (await _client.SendAsync(edit)).StatusCode);

        Assert.Equal(HttpStatusCode.OK,
            (await SendAsync(HttpMethod.Put, $"/api/User/{user1.Id}/role", adminToken.Token,
                new ChangeUserRoleDTO { Role = "Employee" })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent,
            (await SendAsync(HttpMethod.Delete, $"/api/Tenants/{tenantId}/users/{user1.Id}",
                adminToken.Token)).StatusCode);

        var afterEdit = await SendAsync(HttpMethod.Get, $"/api/User/{user1.Id}", adminToken.Token);
        Assert.Equal(HttpStatusCode.OK, afterEdit.StatusCode);
        var edited = await afterEdit.Content.ReadFromJsonAsync<UserResponseDTO>();
        Assert.Equal("Renamed", edited!.FirstName);
        Assert.Equal("renamed.person@user.crud", edited.Email);
        Assert.Null(edited.TenantId);

        var role = await SendAsync(HttpMethod.Get, $"/api/User/{user1.Id}/role", adminToken.Token);
        Assert.Equal("Employee", (await role.Content.ReadFromJsonAsync<RoleDto>())!.Role);

        // Deactivate ends the user's open session and blocks sign-in.
        Assert.Equal(HttpStatusCode.OK,
            (await SendAsync(HttpMethod.Put, $"/api/User/deactivate/{user1.Id}", adminToken.Token)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await SendAsync(HttpMethod.Get, "/api/Stores", ownTokens.Token)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await _client.PostAsJsonAsync("/api/Auth/login",
                new { email = "renamed.person@user.crud", password = NewPassword })).StatusCode);

        // Reactivate: sign-in works again.
        Assert.Equal(HttpStatusCode.OK,
            (await SendAsync(HttpMethod.Put, $"/api/User/reactivate/{user1.Id}", adminToken.Token)).StatusCode);
        var backIn = await LoginAsync("renamed.person@user.crud", NewPassword);
        Assert.False(string.IsNullOrWhiteSpace(backIn.Token));

        // Delete: the account is gone.
        Assert.Equal(HttpStatusCode.OK,
            (await SendAsync(HttpMethod.Delete, $"/api/User/{user1.Id}", adminToken.Token)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await SendAsync(HttpMethod.Get, $"/api/User/{user1.Id}", adminToken.Token)).StatusCode);
    }

    private sealed class RoleDto
    {
        public string Role { get; set; } = string.Empty;
    }

    private async Task<RegisterDTO> RegisterAsync()
    {
        var dto = new RegisterDTO
        {
            FirstName = "Owner",
            LastName = "Crud",
            Email = $"crud.{Guid.NewGuid():N}@user.crud",
            Username = $"crud{Guid.NewGuid():N}",
            Password = Password
        };
        var response = await _client.PostAsJsonAsync("/api/Auth/register", dto);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return dto;
    }

    private async Task<AuthTokensDTO> LoginAsync(string email, string password)
    {
        var response = await _client.PostAsJsonAsync("/api/Auth/login", new { email, password });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<AuthTokensDTO>())!;
    }

    private async Task<HttpResponseMessage> SendAsync(
        HttpMethod method, string url, string token, object? body = null)
    {
        var request = new HttpRequestMessage(method, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (body is not null) request.Content = JsonContent.Create(body);
        return await _client.SendAsync(request);
    }
}
