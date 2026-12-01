using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FastBip.Data;
using FastBip.DTOs.Auth;
using FastBip.DTOs.Tenant;
using FastBip.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FastBip.Tests.Integration;

/// <summary>
/// Signup is the SaaS entry point: an account alone is useless, so registration
/// must leave the user inside a workspace with a plan. These tests go through the
/// real HTTP pipeline and then read the rows back.
/// </summary>
public sealed class RegistrationApiTests : IClassFixture<FastBipApiFactory>
{
    private const string Password = "FastBipTest!2026";

    private readonly FastBipApiFactory _factory;
    private readonly HttpClient _client;

    public RegistrationApiTests(FastBipApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Register_CreatesTheWorkspaceOnATrial()
    {
        var account = NewAccount();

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

        using var scope = _factory.CreateServiceScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var user = await db.Users.SingleAsync(row => row.UserName == account.Username);
        Assert.False(string.IsNullOrEmpty(user.TenantId?.ToString()));

        var tenant = await db.Tenants.SingleAsync(row => row.Id == user.TenantId!.Value);
        Assert.Equal(account.BusinessName, tenant.Name);
        Assert.Equal(TenantPlan.Trial, tenant.Plan);
        Assert.Equal(SubscriptionStatus.Trialing, tenant.Status);
        Assert.NotNull(tenant.TrialEndsAt);
        Assert.True(tenant.TrialEndsAt > DateTime.UtcNow, "a new workspace must have trial time left");
    }

    [Fact]
    public async Task Register_WithoutBusinessName_NamesTheWorkspaceAfterTheOwner()
    {
        var account = NewAccount();

        var response = await _client.PostAsJsonAsync("/api/Auth/register", new RegisterDTO
        {
            FirstName = "Grace",
            LastName = "Hopper",
            Email = account.Email,
            Username = account.Username,
            Password = Password
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var scope = _factory.CreateServiceScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var user = await db.Users.SingleAsync(row => row.UserName == account.Username);
        var tenant = await db.Tenants.SingleAsync(row => row.Id == user.TenantId!.Value);

        Assert.Equal("Grace Hopper's business", tenant.Name);
    }

    [Fact]
    public async Task WorkspaceEndpoint_ReportsPlanAndLimitsToTheOwner()
    {
        var account = NewAccount();

        var register = await _client.PostAsJsonAsync("/api/Auth/register", new RegisterDTO
        {
            FirstName = "Katherine",
            LastName = "Johnson",
            Email = account.Email,
            Username = account.Username,
            Password = Password,
            BusinessName = account.BusinessName
        });
        Assert.Equal(HttpStatusCode.OK, register.StatusCode);

        var login = await _client.PostAsJsonAsync("/api/Auth/login", new
        {
            username = account.Username,
            password = Password
        });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);

        var tokens = await login.Content.ReadFromJsonAsync<AuthTokensDTO>();
        Assert.NotNull(tokens);

        var request = new HttpRequestMessage(HttpMethod.Get, "/api/Tenants/mine");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", tokens!.Token);

        var mine = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, mine.StatusCode);

        var tenant = await mine.Content.ReadFromJsonAsync<TenantResponseDTO>();
        Assert.NotNull(tenant);
        Assert.Equal(account.BusinessName, tenant!.Name);
        Assert.Equal("Trial", tenant.Plan);
        Assert.Equal("Trialing", tenant.Status);
        Assert.Equal(1, tenant.StoreLimit);
        Assert.Equal(3, tenant.EmployeeLimit);
        Assert.Equal(0, tenant.StoreCount);
    }

    [Fact]
    public async Task Register_WithATakenWorkspaceName_IsABadRequestAndLeavesNoAccount()
    {
        var first = NewAccount();
        var second = NewAccount();

        var created = await _client.PostAsJsonAsync("/api/Auth/register", new RegisterDTO
        {
            FirstName = "Mary",
            LastName = "Jackson",
            Email = first.Email,
            Username = first.Username,
            Password = Password,
            BusinessName = first.BusinessName
        });
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);

        // Same business name, different person: the unique index would otherwise
        // surface as a 500 from a raw database constraint violation.
        var duplicate = await _client.PostAsJsonAsync("/api/Auth/register", new RegisterDTO
        {
            FirstName = "Mary",
            LastName = "Jackson",
            Email = second.Email,
            Username = second.Username,
            Password = Password,
            BusinessName = first.BusinessName
        });

        Assert.Equal(HttpStatusCode.BadRequest, duplicate.StatusCode);

        using var scope = _factory.CreateServiceScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        Assert.False(await db.Users.AnyAsync(row => row.UserName == second.Username));
    }

    private sealed record Account(string Username, string Email, string BusinessName);

    private static Account NewAccount()
    {
        var suffix = Guid.NewGuid().ToString("N")[..10];

        return new Account(
            Username: $"owner{suffix}",
            Email: $"owner{suffix}@example.test",
            BusinessName: $"Bistro {suffix}");
    }
}
