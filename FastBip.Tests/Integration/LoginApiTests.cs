using System.Net;
using System.Net.Http.Json;
using FastBip.Data;
using FastBip.DTOs.Auth;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FastBip.Tests.Integration;

/// <summary>
/// Sign-in has to accept either identifier. Accounts imported from the old
/// database can carry an email without Identity's normalised copy, which used to
/// make the email path fail while the username path kept working.
/// </summary>
public sealed class LoginApiTests : IClassFixture<FastBipApiFactory>
{
    private const string Password = "FastBipTest!2026";

    private readonly FastBipApiFactory _factory;
    private readonly HttpClient _client;

    public LoginApiTests(FastBipApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Login_WithEmail_Succeeds()
    {
        var account = await RegisterAsync();

        var response = await LoginAsync(new { email = account.Email, password = Password });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var tokens = await response.Content.ReadFromJsonAsync<AuthTokensDTO>();
        Assert.False(string.IsNullOrWhiteSpace(tokens?.Token));
    }

    [Fact]
    public async Task Login_WithEmail_RepairsAMissingNormalisedEmail()
    {
        var account = await RegisterAsync();

        using (var scope = _factory.CreateServiceScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var user = await db.Users.SingleAsync(row => row.UserName == account.Username);
            user.NormalizedEmail = string.Empty;
            await db.SaveChangesAsync();
        }

        var response = await LoginAsync(new { email = account.Email, password = Password });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using (var scope = _factory.CreateServiceScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var user = await db.Users.AsNoTracking()
                .SingleAsync(row => row.UserName == account.Username);

            Assert.Equal(account.Email.ToUpperInvariant(), user.NormalizedEmail);
        }
    }

    [Fact]
    public async Task DeactivatedAccount_WrongPassword_DoesNotRevealTheBan()
    {
        var account = await RegisterAsync();

        using (var scope = _factory.CreateServiceScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var user = await db.Users.SingleAsync(row => row.UserName == account.Username);
            user.IsDeactivated = true;
            await db.SaveChangesAsync();
        }

        // Wrong password: the same generic answer as an unknown account.
        var wrong = await LoginAsync(new { email = account.Email, password = "WrongPassword!2026" });
        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
        Assert.Contains("Invalid credentials.", await wrong.Content.ReadAsStringAsync());
        Assert.DoesNotContain("banned", await wrong.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);

        // Right password: now the ban is explained, and no token is issued.
        var right = await LoginAsync(new { email = account.Email, password = Password });
        Assert.Equal(HttpStatusCode.Unauthorized, right.StatusCode);
        Assert.Contains("banned", await right.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task RefreshToken_IsSingleUse()
    {
        var account = await RegisterAsync();

        var login = await LoginAsync(new { email = account.Email, password = Password });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var tokens = await login.Content.ReadFromJsonAsync<AuthTokensDTO>();
        Assert.NotNull(tokens);

        var first = await _client.PostAsJsonAsync(
            "/api/Auth/refresh", new { refreshToken = tokens!.RefreshToken });
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        var rotated = await first.Content.ReadFromJsonAsync<AuthTokensDTO>();
        Assert.False(string.IsNullOrWhiteSpace(rotated?.RefreshToken));
        Assert.NotEqual(tokens.RefreshToken, rotated!.RefreshToken);

        // Replaying the old token after a rotation is refused.
        var replay = await _client.PostAsJsonAsync(
            "/api/Auth/refresh", new { refreshToken = tokens.RefreshToken });
        Assert.Equal(HttpStatusCode.Unauthorized, replay.StatusCode);

        // The rotated token is the only one that still works.
        var next = await _client.PostAsJsonAsync(
            "/api/Auth/refresh", new { refreshToken = rotated.RefreshToken });
        Assert.Equal(HttpStatusCode.OK, next.StatusCode);
    }

    private Task<HttpResponseMessage> LoginAsync(object payload) =>
        _client.PostAsJsonAsync("/api/Auth/login", payload);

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
            Password = Password,
            BusinessName = account.BusinessName
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        return account;
    }

    private sealed record Account(string Username, string Email, string BusinessName);
}
