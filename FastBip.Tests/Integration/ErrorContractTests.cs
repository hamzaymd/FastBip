using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FastBip.DTOs.Auth;
using Xunit;

namespace FastBip.Tests.Integration;

/// <summary>
/// The API answers every expected failure with RFC 7807 ProblemDetails, produced
/// by one middleware instead of per-controller try/catch blocks. These tests hold
/// that contract, including the `message` field older clients read.
/// </summary>
public sealed class ErrorContractTests : IClassFixture<FastBipApiFactory>
{
    private readonly HttpClient _client;

    public ErrorContractTests(FastBipApiFactory factory) => _client = factory.CreateClient();

    [Fact]
    public async Task UnknownOrder_Answers404ProblemDetails()
    {
        var response = await _client.GetAsync("/api/public/orders/unknown-token");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);

        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(404, problem.GetProperty("status").GetInt32());
        Assert.Equal("Order not found or expired.", problem.GetProperty("detail").GetString());

        // Compatibility: the SPA reads `message`, so the extension keeps working.
        Assert.Equal("Order not found or expired.", problem.GetProperty("message").GetString());
        Assert.False(string.IsNullOrEmpty(problem.GetProperty("traceId").GetString()));
    }

    [Fact]
    public async Task BadCredentials_Answer401WithAReasonAndNoInternalDetail()
    {
        var response = await _client.PostAsJsonAsync("/api/Auth/login", new LoginDTO
        {
            Username = "nobody-here",
            Password = "not-the-password"
        });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);

        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal("Invalid credentials.", problem.GetProperty("message").GetString());
        // A wrong password must never explain whether the account exists.
        Assert.DoesNotContain("not-the-password", problem.GetRawText());
    }

    [Fact]
    public async Task HealthEndpoint_AnswersHealthyWhenTheDatabaseResponds()
    {
        var response = await _client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task ProtectedOrderRoutes_StillAnswer401()
    {
        // Authentication itself rejects before a controller runs; the error
        // middleware must not turn that into a ProblemDetails 500.
        var response = await _client.GetAsync("/api/orders?storeId=00000000-0000-0000-0000-000000000001");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
