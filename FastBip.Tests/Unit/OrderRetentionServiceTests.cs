using FastBip.Data;
using FastBip.Models;
using FastBip.Services;
using FastBip.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace FastBip.Tests.Unit;

/// <summary>
/// Retention cleanup must delete orders older than the configured window, let
/// their customer push subscriptions go with them, keep fresh orders, and drop
/// expired refresh tokens so those tables do not grow without bound.
/// </summary>
public sealed class OrderRetentionServiceTests : IDisposable
{
    private readonly SqliteTestDatabase _database = new();
    private readonly ServiceProvider _provider;

    public OrderRetentionServiceTests()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Orders:RetentionHours"] = "24",
                ["Orders:CleanupIntervalMinutes"] = "30"
            })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddScoped(_ => _database.CreateContext());

        _provider = services.BuildServiceProvider();
    }

    public void Dispose()
    {
        _provider.Dispose();
        _database.Dispose();
    }

    [Fact]
    public async Task Cleanup_RemovesOldOrdersTheirSubscriptionsAndExpiredRefreshTokens()
    {
        var now = DateTime.UtcNow;
        Guid oldOrderId;
        Guid newOrderId;
        Guid liveTokenId;
        Guid expiredTokenId;

        await using (var context = _database.CreateContext())
        {
            var store = await TestData.SeedStoreAsync(context);

            var oldOrder = NewOrder(store.Id, "1", now.AddHours(-25));
            var newOrder = NewOrder(store.Id, "2", now.AddHours(-1));

            context.Orders.AddRange(oldOrder, newOrder);

            context.PushSubscriptions.AddRange(
                new PushSubscription
                {
                    OrderId = oldOrder.Id,
                    Endpoint = "https://fcm.googleapis.com/old",
                    P256dh = "old-p256dh",
                    Auth = "old-auth"
                },
                new PushSubscription
                {
                    OrderId = newOrder.Id,
                    Endpoint = "https://fcm.googleapis.com/new",
                    P256dh = "new-p256dh",
                    Auth = "new-auth"
                });

            context.Users.Add(new AppUser
            {
                Id = "user-1",
                UserName = "retention-user",
                Email = "retention@example.test"
            });

            var liveToken = new RefreshToken
            {
                UserId = "user-1",
                TokenHash = new string('a', 64),
                CreatedAt = now,
                ExpiresAt = now.AddDays(7)
            };
            var expiredToken = new RefreshToken
            {
                UserId = "user-1",
                TokenHash = new string('b', 64),
                CreatedAt = now.AddDays(-20),
                ExpiresAt = now.AddDays(-6)
            };

            context.RefreshTokens.AddRange(liveToken, expiredToken);
            await context.SaveChangesAsync();

            oldOrderId = oldOrder.Id;
            newOrderId = newOrder.Id;
            liveTokenId = liveToken.Id;
            expiredTokenId = expiredToken.Id;
        }

        var service = new OrderRetentionService(
            _provider.GetRequiredService<IServiceScopeFactory>(),
            _provider.GetRequiredService<IConfiguration>(),
            NullLogger<OrderRetentionService>.Instance);

        await service.DeleteExpiredOrdersAsync(CancellationToken.None);

        await using (var context = _database.CreateContext())
        {
            Assert.False(await context.Orders.AnyAsync(order => order.Id == oldOrderId));
            Assert.True(await context.Orders.AnyAsync(order => order.Id == newOrderId));

            Assert.False(await context.PushSubscriptions.AnyAsync(
                subscription => subscription.OrderId == oldOrderId));
            Assert.True(await context.PushSubscriptions.AnyAsync(
                subscription => subscription.OrderId == newOrderId));

            Assert.False(await context.RefreshTokens.AnyAsync(token => token.Id == expiredTokenId));
            Assert.True(await context.RefreshTokens.AnyAsync(token => token.Id == liveTokenId));
        }
    }

    [Fact]
    public async Task Cleanup_RefusesANonPositiveRetentionWindow()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Orders:RetentionHours"] = "0"
            })
            .Build();

        var service = new OrderRetentionService(
            _provider.GetRequiredService<IServiceScopeFactory>(),
            configuration,
            NullLogger<OrderRetentionService>.Instance);

        Guid orderId;
        await using (var context = _database.CreateContext())
        {
            var store = await TestData.SeedStoreAsync(context);
            var order = NewOrder(store.Id, "1", DateTime.UtcNow.AddHours(-48));
            context.Orders.Add(order);
            await context.SaveChangesAsync();
            orderId = order.Id;
        }

        await service.DeleteExpiredOrdersAsync(CancellationToken.None);

        await using (var context = _database.CreateContext())
        {
            // A bad setting must never wipe the order table.
            Assert.True(await context.Orders.AnyAsync(order => order.Id == orderId));
        }
    }

    private static Order NewOrder(Guid storeId, string number, DateTime createdAt) => new()
    {
        Id = Guid.NewGuid(),
        StoreId = storeId,
        OrderNumber = number,
        Status = OrderStatus.Completed,
        CustomerTokenHash = TestData.TokenHash($"token-{number}"),
        CustomerToken = $"token-{number}",
        CreatedAt = createdAt,
        ExpiresAt = createdAt.AddHours(24)
    };
}
