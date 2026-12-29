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
/// Changing a password from the profile or deactivating an account must end
/// every existing session immediately: old access tokens get 401 on their next
/// request, and old refresh tokens cannot mint new ones.
/// </summary>
public sealed class SessionRevocationApiTests : IClassFixture<FastBipApiFactory>
{
    private const string InitialPassword = "FastBipTest!2026";
    private const string NewPassword = "ProfileChange!2026";

    private readonly FastBipApiFactory _factory;
    private readonly HttpClient _client;

    public SessionRevocationApiTests(FastBipApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task ChangePassword_FromProfile_EndsOldSessions()
    {
        var account = await RegisterAsync();
        var oldTokens = await LoginAsync(account.Email, InitialPassword);

        // The old access token works before the change.
        var before = await PushStatusAsync(oldTokens.Token);
        Assert.Equal(HttpStatusCode.OK, before.StatusCode);

        var change = new HttpRequestMessage(HttpMethod.Put, "/api/User/changePassword")
        {
            Content = JsonContent.Create(new ChangePasswordDTO
            {
                CurrentPassword = InitialPassword,
                NewPassword = NewPassword,
                ConfirmNewPassword = NewPassword
            })
        };
        change.Headers.Authorization = new AuthenticationHeaderValue("Bearer", oldTokens.Token);

        var changeResponse = await _client.SendAsync(change);
        Assert.Equal(HttpStatusCode.OK, changeResponse.StatusCode);

        // Old access token, refresh token and password all stop working.
        var after = await PushStatusAsync(oldTokens.Token);
        Assert.Equal(HttpStatusCode.Unauthorized, after.StatusCode);

        var oldRefresh = await _client.PostAsJsonAsync(
            "/api/Auth/refresh", new { refreshToken = oldTokens.RefreshToken });
        Assert.Equal(HttpStatusCode.Unauthorized, oldRefresh.StatusCode);

        var oldLogin = await _client.PostAsJsonAsync(
            "/api/Auth/login", new { email = account.Email, password = InitialPassword });
        Assert.Equal(HttpStatusCode.Unauthorized, oldLogin.StatusCode);

        // The new password signs in, and its access token is accepted.
        var newTokens = await LoginAsync(account.Email, NewPassword);
        var newAccess = await PushStatusAsync(newTokens.Token);
        Assert.Equal(HttpStatusCode.OK, newAccess.StatusCode);
    }

    [Fact]
    public async Task DeactivateAccount_EndsOldSessions()
    {
        var adminAccount = await RegisterAsync();
        var targetAccount = await RegisterAsync();

        // The admin calls the endpoint; the target account is the one deactivated.
        string targetId;
        using (var scope = _factory.CreateServiceScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<FastBip.Models.AppUser>>();

            var admin = await db.Users.SingleAsync(row => row.Email == adminAccount.Email);
            var added = await userManager.AddToRoleAsync(admin, "Admin");
            Assert.True(added.Succeeded);

            var target = await db.Users.SingleAsync(row => row.Email == targetAccount.Email);
            targetId = target.Id;
        }

        var adminTokens = await LoginAsync(adminAccount.Email, InitialPassword);
        var oldTokens = await LoginAsync(targetAccount.Email, InitialPassword);

        var before = await PushStatusAsync(oldTokens.Token);
        Assert.Equal(HttpStatusCode.OK, before.StatusCode);

        var deactivate = new HttpRequestMessage(
            HttpMethod.Put, $"/api/User/deactivate/{targetId}");
        deactivate.Headers.Authorization =
            new AuthenticationHeaderValue("Bearer", adminTokens.Token);

        var deactivateResponse = await _client.SendAsync(deactivate);
        Assert.Equal(HttpStatusCode.OK, deactivateResponse.StatusCode);

        // The deactivated account cannot keep using its old tokens or sign in.
        var after = await PushStatusAsync(oldTokens.Token);
        Assert.Equal(HttpStatusCode.Unauthorized, after.StatusCode);

        var oldRefresh = await _client.PostAsJsonAsync(
            "/api/Auth/refresh", new { refreshToken = oldTokens.RefreshToken });
        Assert.Equal(HttpStatusCode.Unauthorized, oldRefresh.StatusCode);

        var login = await _client.PostAsJsonAsync(
            "/api/Auth/login", new { email = targetAccount.Email, password = InitialPassword });
        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
    }

    private async Task<AuthTokensDTO> LoginAsync(string email, string password)
    {
        var response = await _client.PostAsJsonAsync(
            "/api/Auth/login", new { email, password });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var tokens = await response.Content.ReadFromJsonAsync<AuthTokensDTO>();
        Assert.False(string.IsNullOrWhiteSpace(tokens?.Token));
        Assert.False(string.IsNullOrWhiteSpace(tokens?.RefreshToken));
        return tokens!;
    }

    private Task<HttpResponseMessage> PushStatusAsync(string accessToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/Push/status");
        request.Headers.Authorization =
            new AuthenticationHeaderValue("Bearer", accessToken);
        return _client.SendAsync(request);
    }

    private async Task<Account> RegisterAsync()
    {
        var suffix = Guid.NewGuid().ToString("N")[..10];
        var account = new Account(
            Username: $"owner{suffix}",
            Email: $"owner{suffix}@example.test",
            BusinessName: $"Bistro {suffix}");

        var response = await _client.PostAsJsonAsync("/api/Auth/register", new RegisterDTO
        {
            FirstName = "Ada",
            LastName = "Lovelace",
            Email = account.Email,
            Username = account.Username,
            Password = InitialPassword,
            BusinessName = account.BusinessName
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        return account;
    }

    private sealed record Account(string Username, string Email, string BusinessName);
}
