using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using FastBip.DTOs.Auth;
using Xunit;

namespace FastBip.Tests.Integration;

/// <summary>
/// Self-service password recovery: the emailed link sets a new password, ends
/// old sessions and cannot be used twice. Unknown emails get the same answer.
/// </summary>
public sealed class PasswordResetApiTests : IClassFixture<FastBipApiFactory>
{
    private const string InitialPassword = "FastBipTest!2026";
    private const string NewPassword = "FreshStart!2026";
    private const string SameAnswer = "If an account exists for that email, a reset link has been sent.";

    private readonly FastBipApiFactory _factory;
    private readonly HttpClient _client;

    public PasswordResetApiTests(FastBipApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task ForgotThenReset_ChangesPasswordAndEndsOldSessions()
    {
        var account = await RegisterAsync();
        _factory.Email.Messages.Clear();

        var oldSession = await _client.PostAsJsonAsync(
            "/api/Auth/login", new { email = account.Email, password = InitialPassword });
        oldSession.EnsureSuccessStatusCode();
        var oldTokens = await oldSession.Content.ReadFromJsonAsync<AuthTokensDTO>();
        Assert.False(string.IsNullOrWhiteSpace(oldTokens?.RefreshToken));
        Assert.False(string.IsNullOrWhiteSpace(oldTokens?.Token));

        // The old access token works before the reset.
        var oldAccessBefore = await PushStatusAsync(oldTokens!.Token);
        Assert.Equal(HttpStatusCode.OK, oldAccessBefore.StatusCode);

        var forgot = await _client.PostAsJsonAsync(
            "/api/Auth/forgot-password", new { email = account.Email, language = "fr" });
        Assert.Equal(HttpStatusCode.OK, forgot.StatusCode);

        var mail = Assert.Single(_factory.Email.Messages);
        Assert.Equal(account.Email, mail.To);
        Assert.Contains("Réinitialiser votre mot de passe", mail.Subject);
        var link = ExtractResetLink(mail.Body);

        var reset = await _client.PostAsJsonAsync(
            "/api/Auth/reset-password",
            new { email = link.Email, token = link.Token, newPassword = NewPassword });
        Assert.Equal(HttpStatusCode.OK, reset.StatusCode);

        // The old password, access token and refresh token from before the reset
        // all stop working immediately.
        var oldLogin = await _client.PostAsJsonAsync(
            "/api/Auth/login", new { email = account.Email, password = InitialPassword });
        Assert.Equal(HttpStatusCode.Unauthorized, oldLogin.StatusCode);

        var oldAccessAfter = await PushStatusAsync(oldTokens.Token);
        Assert.Equal(HttpStatusCode.Unauthorized, oldAccessAfter.StatusCode);

        var oldRefresh = await _client.PostAsJsonAsync(
            "/api/Auth/refresh", new { refreshToken = oldTokens.RefreshToken });
        Assert.Equal(HttpStatusCode.Unauthorized, oldRefresh.StatusCode);

        // The new password works, and the new access token is accepted.
        var newLogin = await _client.PostAsJsonAsync(
            "/api/Auth/login", new { email = account.Email, password = NewPassword });
        Assert.Equal(HttpStatusCode.OK, newLogin.StatusCode);
        var newTokens = await newLogin.Content.ReadFromJsonAsync<AuthTokensDTO>();
        Assert.False(string.IsNullOrWhiteSpace(newTokens?.Token));
        var newAccess = await PushStatusAsync(newTokens!.Token);
        Assert.Equal(HttpStatusCode.OK, newAccess.StatusCode);

        // The same link cannot be used a second time.
        var reuse = await _client.PostAsJsonAsync(
            "/api/Auth/reset-password",
            new { email = link.Email, token = link.Token, newPassword = "Another!2026Pass" });
        Assert.Equal(HttpStatusCode.BadRequest, reuse.StatusCode);
    }

    [Fact]
    public async Task ForgotPassword_UnknownEmail_AnswersTheSameAndSendsNothing()
    {
        _factory.Email.Messages.Clear();

        var response = await _client.PostAsJsonAsync(
            "/api/Auth/forgot-password",
            new { email = $"nobody{Guid.NewGuid():N}@example.test", language = "en" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<MessageBody>();
        Assert.Equal(SameAnswer, body?.Message);
        Assert.Empty(_factory.Email.Messages);
    }

    [Fact]
    public async Task ResetPassword_WrongToken_ReturnsOneGenericMessage()
    {
        var account = await RegisterAsync();

        var response = await _client.PostAsJsonAsync(
            "/api/Auth/reset-password",
            new { email = account.Email, token = "not-a-real-token", newPassword = NewPassword });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ErrorBody>();
        Assert.NotNull(body);
        Assert.Equal(
            ["This reset link is invalid or has expired. Request a new one."],
            body.Errors);
    }

    [Fact]
    public async Task ForgotPassword_WhenEmailIsNotConfigured_Returns503()
    {
        var account = await RegisterAsync();
        _factory.Email.IsConfigured = false;

        try
        {
            var response = await _client.PostAsJsonAsync(
                "/api/Auth/forgot-password", new { email = account.Email, language = "en" });

            Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
            Assert.Contains(
                "Email sending is not configured on the server.",
                await response.Content.ReadAsStringAsync());
        }
        finally
        {
            _factory.Email.IsConfigured = true;
        }
    }

    private static (string Email, string Token) ExtractResetLink(string body)
    {
        var match = Regex.Match(
            body,
            @"https://frontend\.test/reset-password\?email=([^&\s]+)&token=(\S+)");

        Assert.True(match.Success, "The email must contain the reset link.");

        return (
            Uri.UnescapeDataString(match.Groups[1].Value),
            Uri.UnescapeDataString(match.Groups[2].Value));
    }

    /// <summary>Any protected GET endpoint; Push status only needs a signed-in user.</summary>
    private Task<HttpResponseMessage> PushStatusAsync(string accessToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/Push/status");
        request.Headers.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);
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

    private sealed record MessageBody(string Message);

    private sealed record ErrorBody(string[] Errors);
}
