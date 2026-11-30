using FastBip.DTOs.Store;
using FastBip.Errors;
using FastBip.Models;
using FastBip.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace FastBip.Tests.Unit;

/// <summary>
/// The workspace plan is only meaningful if the server enforces it. These tests
/// create stores through the real <see cref="FastBip.Services.StoreService"/> and
/// assert that the plan, not the client, decides.
/// </summary>
public sealed class StoreServiceTests : IDisposable
{
    private readonly StoreServiceFixture _fixture = new();

    public void Dispose() => _fixture.Dispose();

    [Fact]
    public async Task TrialPlan_AllowsOneStoreAndThenRefuses()
    {
        var (tenant, userId) = await _fixture.SeedWorkspaceAsync(
            TenantPlan.Trial,
            SubscriptionStatus.Trialing);

        var first = await _fixture.Service.CreateForUserAsync(
            userId,
            new CreateStoreDTO { Name = "Counter" });

        Assert.NotNull(first);
        Assert.Equal(tenant.Id, first!.TenantId);

        // Trial allows a single store; the second must fail with a message the
        // owner can act on, not a database error.
        var error = await Assert.ThrowsAsync<BadRequestException>(() =>
            _fixture.Service.CreateForUserAsync(userId, new CreateStoreDTO { Name = "Terrace" }));

        Assert.Contains("1 store", error.Message);
        Assert.Equal(1, await _fixture.Context.Stores.CountAsync(store => store.TenantId == tenant.Id));
    }

    [Fact]
    public async Task PaidPlan_AllowsSeveralStores()
    {
        var (tenant, userId) = await _fixture.SeedWorkspaceAsync(
            TenantPlan.Starter,
            SubscriptionStatus.Active);

        await _fixture.Service.CreateForUserAsync(userId, new CreateStoreDTO { Name = "Counter" });
        await _fixture.Service.CreateForUserAsync(userId, new CreateStoreDTO { Name = "Terrace" });
        await _fixture.Service.CreateForUserAsync(userId, new CreateStoreDTO { Name = "Takeaway" });

        Assert.Equal(3, await _fixture.Context.Stores.CountAsync(store => store.TenantId == tenant.Id));

        // Starter stops at three.
        await Assert.ThrowsAsync<BadRequestException>(() =>
            _fixture.Service.CreateForUserAsync(userId, new CreateStoreDTO { Name = "Fourth" }));
    }

    [Fact]
    public async Task SuspendedWorkspace_CannotCreateStores()
    {
        var (_, userId) = await _fixture.SeedWorkspaceAsync(
            TenantPlan.Pro,
            SubscriptionStatus.Suspended);

        var error = await Assert.ThrowsAsync<BadRequestException>(() =>
            _fixture.Service.CreateForUserAsync(userId, new CreateStoreDTO { Name = "Counter" }));

        // Even a large plan cannot write while the subscription is suspended.
        Assert.Contains("suspended", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0, await _fixture.Context.Stores.CountAsync());
    }
}
