using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FastBip.Data;
using FastBip.DTOs.Auth;
using FastBip.DTOs.Users;
using FastBip.Errors;
using FastBip.Models;
using FastBip.Services.Interfaces;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FastBip.Tests.Integration;

/// <summary>
/// Security regression tests for the Phase 2 P0 fixes: diagnostics page gating
/// (F-09), input length limits (F-10) and admin lock-out guards (F-12).
/// </summary>
public sealed class SecurityP0ApiTests : IClassFixture<FastBipApiFactory>
{
    private const string Password = "FastBipTest!2026";

    private readonly FastBipApiFactory _factory;
    private readonly HttpClient _client;

    public SecurityP0ApiTests(FastBipApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task PushTestPage_Is404AndKeepsCsp_WhenDemoIsOff()
    {
        var response = await _client.GetAsync("/push-test.html");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.True(response.Headers.Contains("Content-Security-Policy"));
    }

    [Fact]
    public async Task OversizedRegistration_Returns400()
    {
        var response = await _client.PostAsJsonAsync("/api/Auth/register", new RegisterDTO
        {
            FirstName = new string('A', 300),
            LastName = "Long",
            Email = $"long.{Guid.NewGuid():N}@input.test",
            Username = $"long{Guid.NewGuid():N}",
            Password = Password
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task OversizedLoginPassword_Returns400()
    {
        var response = await _client.PostAsJsonAsync("/api/Auth/login", new LoginDTO
        {
            Email = "nobody@input.test",
            Password = new string('x', 500)
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task OversizedProfileInput_Returns400()
    {
        var dto = await RegisterAsync();
        var tokens = await LoginAsync(dto.Email, Password);

        var longName = await SendAsync(
            HttpMethod.Put,
            "/api/User/updateProfile",
            tokens.Token,
            new UpdateProfileDTO
            {
                FirstName = new string('B', 300),
                LastName = "Ok",
                Email = dto.Email
            });
        Assert.Equal(HttpStatusCode.BadRequest, longName.StatusCode);

        var longEmail = await SendAsync(
            HttpMethod.Put,
            "/api/User/updateProfile",
            tokens.Token,
            new UpdateProfileDTO
            {
                FirstName = "Ok",
                LastName = "Ok",
                Email = new string('e', 250) + "@input.test"
            });
        Assert.Equal(HttpStatusCode.BadRequest, longEmail.StatusCode);
    }

    [Fact]
    public async Task Admin_CannotDeactivateDeleteOrDemoteSelf()
    {
        var (admin, adminId) = await RegisterAdminAsync();
        var tokens = await LoginAsync(admin.Email, Password);

        var deactivate = await SendAsync(
            HttpMethod.Put, $"/api/User/deactivate/{adminId}", tokens.Token);
        Assert.Equal(HttpStatusCode.BadRequest, deactivate.StatusCode);

        var role = await SendAsync(
            HttpMethod.Put,
            $"/api/User/{adminId}/role",
            tokens.Token,
            new ChangeUserRoleDTO { Role = "Employee" });
        Assert.Equal(HttpStatusCode.BadRequest, role.StatusCode);

        var delete = await SendAsync(
            HttpMethod.Delete, $"/api/User/{adminId}", tokens.Token);
        Assert.Equal(HttpStatusCode.BadRequest, delete.StatusCode);

        using var scope = _factory.CreateServiceScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var still = await db.Users.AsNoTracking().SingleAsync(user => user.Id == adminId);

        Assert.False(still.IsDeactivated);
    }

    [Fact]
    public async Task LastActiveAdmin_CannotBeDeactivatedDeletedOrDemoted()
    {
        var (_, adminId) = await RegisterAdminAsync();

        using var scope = _factory.CreateServiceScope();

        // Other tests in this class may have created admins in the shared
        // database. Deactivate them directly so this account is the last one.
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        foreach (var other in await userManager.GetUsersInRoleAsync("Admin"))
        {
            if (other.Id == adminId || other.IsDeactivated)
                continue;

            other.IsDeactivated = true;
            await userManager.UpdateAsync(other);
        }

        var service = scope.ServiceProvider.GetRequiredService<IUserService>();

        await Assert.ThrowsAsync<BadRequestException>(
            () => service.DeactivateUserAsync(adminId));
        await Assert.ThrowsAsync<BadRequestException>(
            () => service.DeleteUserAsync(adminId));
        await Assert.ThrowsAsync<BadRequestException>(
            () => service.ChangeUserRoleAsync(adminId, "Employee"));

        var stillAdmin = await db.Users.AsNoTracking().SingleAsync(u => u.Id == adminId);
        Assert.False(stillAdmin.IsDeactivated);
        Assert.True(await userManager.IsInRoleAsync(stillAdmin, "Admin"));
    }

    [Fact]
    public async Task ChangedPasswordAtSharedMaximum_CanStillSignIn()
    {
        var dto = await RegisterAsync();
        var tokens = await LoginAsync(dto.Email, Password);

        // 100 characters: the shared maximum of register, login and change password.
        var newPassword = "Aa1!" + new string('x', 96);

        var change = await SendAsync(
            HttpMethod.Put,
            "/api/User/changePassword",
            tokens.Token,
            new ChangePasswordDTO
            {
                CurrentPassword = Password,
                NewPassword = newPassword,
                ConfirmNewPassword = newPassword
            });
        Assert.Equal(HttpStatusCode.OK, change.StatusCode);

        var signedIn = await LoginAsync(dto.Email, newPassword);
        Assert.False(string.IsNullOrWhiteSpace(signedIn.Token));
    }

    [Fact]
    public async Task UsernameAtSharedMaximum_CanSignIn()
    {
        var username = new string('u', 100);
        var dto = new RegisterDTO
        {
            FirstName = "Owner",
            LastName = "Security",
            Email = $"sec.{Guid.NewGuid():N}@p0.test",
            Username = username,
            Password = Password,
            BusinessName = $"P0 {Guid.NewGuid():N}"
        };

        var register = await _client.PostAsJsonAsync("/api/Auth/register", dto);
        Assert.Equal(HttpStatusCode.OK, register.StatusCode);

        // Login must accept the same maximum length as registration.
        var login = await _client.PostAsJsonAsync(
            "/api/Auth/login", new { username, password = Password });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
    }

    private async Task<RegisterDTO> RegisterAsync()
    {
        var dto = new RegisterDTO
        {
            FirstName = "Owner",
            LastName = "Security",
            Email = $"sec.{Guid.NewGuid():N}@p0.test",
            Username = $"sec{Guid.NewGuid():N}",
            Password = Password,
            BusinessName = $"P0 {Guid.NewGuid():N}"
        };

        var response = await _client.PostAsJsonAsync("/api/Auth/register", dto);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return dto;
    }

    private async Task<(RegisterDTO Dto, string Id)> RegisterAdminAsync()
    {
        var dto = await RegisterAsync();

        using var scope = _factory.CreateServiceScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var user = await db.Users.SingleAsync(row => row.Email == dto.Email);

        Assert.True((await userManager.AddToRoleAsync(user, "Admin")).Succeeded);

        return (dto, user.Id);
    }

    private async Task<AuthTokensDTO> LoginAsync(string email, string password)
    {
        var response = await _client.PostAsJsonAsync(
            "/api/Auth/login", new { email, password });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<AuthTokensDTO>())!;
    }

    private async Task<HttpResponseMessage> SendAsync(
        HttpMethod method, string url, string token, object? body = null)
    {
        var request = new HttpRequestMessage(method, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (body is not null)
            request.Content = JsonContent.Create(body);

        return await _client.SendAsync(request);
    }
}
