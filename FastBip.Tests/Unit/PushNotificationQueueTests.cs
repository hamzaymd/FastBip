using FastBip.Models;
using FastBip.Services.Interfaces;
using FastBip.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace FastBip.Tests.Unit;

/// <summary>
/// Unit tests for the durable outbox: what gets queued, how often an
/// unacknowledged customer alert repeats, and when a delivery is retried or
/// dropped.
/// <para>
/// The worker is a <see cref="BackgroundService"/>, so its loop is not started
/// here. Each test runs one <c>ProcessDueAsync</c> pass and asserts on the row,
/// which makes the 20 s repeat and the retry backoff deterministic instead of
/// timing-dependent.
/// </para>
/// </summary>
public sealed class PushNotificationQueueTests : IDisposable
{
    private static readonly PushPayload ReadyAlert = new(
        "Order #7 is ready",
        "Your order is ready for pickup.",
        "/order/token-7",
        "order-ready-7");

    private readonly QueueFixture _fixture = new();

    public void Dispose() => _fixture.Dispose();

    [Fact]
    public async Task EnqueueOrderAsync_QueuesTheFirstAlertPlusItsRepeats()
    {
        var orderId = Guid.NewGuid();

        // alerts: 15 means one immediate delivery and 14 repeats.
        await _fixture.Queue.EnqueueOrderAsync(orderId, ReadyAlert, alerts: 15);

        await using var context = _fixture.CreateContext();
        var item = await context.PushOutbox.SingleAsync();

        Assert.Equal(14, item.RemainingAlerts);
        Assert.Equal(orderId, item.OrderId);
        Assert.Null(item.StoreId);
        Assert.Null(item.CompletedAt);
        Assert.Equal(ReadyAlert.Tag, item.Tag);
        Assert.True(item.NextAttemptAt <= DateTime.UtcNow, "the first alert must be due immediately");
    }

    [Fact]
    public async Task EnqueueOrderAsync_ReminderWaitsForItsDelayThenRepeatsEvery40Seconds()
    {
        var orderId = Guid.NewGuid();
        var reminder = ReadyAlert with
        {
            Title = "Reminder: order #7 is ready",
            Tag = "order-reminder-7"
        };

        await _fixture.Queue.EnqueueOrderAsync(
            orderId,
            reminder,
            alerts: 3,
            delay: TimeSpan.FromSeconds(40),
            repeatEvery: TimeSpan.FromSeconds(40));

        var item = await ReadAsync(orderId);
        Assert.Equal(2, item.RemainingAlerts);
        Assert.Equal(40, item.RepeatIntervalSeconds);
        AssertNear(item.NextAttemptAt, TimeSpan.FromSeconds(40));

        // Nothing is sent before the delay has passed.
        await _fixture.Queue.ProcessDueAsync(CancellationToken.None);
        Assert.Empty(_fixture.Push.Calls);

        await MakeDueAsync(item.Id);
        await _fixture.Queue.ProcessDueAsync(CancellationToken.None);

        var delivered = Assert.Single(_fixture.Push.Calls);
        Assert.Equal("Reminder: order #7 is ready", delivered.Payload.Title);
        Assert.Equal("order-reminder-7", delivered.Payload.Tag);

        // The next reminder is 40 s away, not 10 s.
        var afterFirst = await ReadAsync(orderId);
        Assert.Equal(1, afterFirst.RemainingAlerts);
        AssertNear(afterFirst.NextAttemptAt, TimeSpan.FromSeconds(40));

        await MakeDueAsync(item.Id);
        await _fixture.Queue.ProcessDueAsync(CancellationToken.None);
        await MakeDueAsync(item.Id);
        await _fixture.Queue.ProcessDueAsync(CancellationToken.None);

        var finished = await ReadAsync(orderId);
        Assert.Equal(0, finished.RemainingAlerts);
        Assert.NotNull(finished.CompletedAt);
        Assert.Equal(3, _fixture.Push.Calls.Count);
    }

    [Fact]
    public async Task EnqueueAsync_StoreAlertIsNotRepeated()
    {
        var storeId = Guid.NewGuid();

        await _fixture.Queue.EnqueueAsync(storeId, ReadyAlert);

        await using var context = _fixture.CreateContext();
        var item = await context.PushOutbox.SingleAsync();

        // Staff devices get one alert: the board is in front of them already.
        Assert.Equal(0, item.RemainingAlerts);
        Assert.Equal(storeId, item.StoreId);
        Assert.Null(item.OrderId);
    }

    [Fact]
    public async Task ProcessDueAsync_RepeatsTheAlertUntilItIsUsedUp()
    {
        var orderId = Guid.NewGuid();
        await _fixture.Queue.EnqueueOrderAsync(orderId, ReadyAlert, alerts: 3);

        await _fixture.Queue.ProcessDueAsync(CancellationToken.None);

        var afterFirst = await ReadAsync(orderId);
        // RemainingAlerts counts the repeats still to come after the delivery
        // that just happened: 3 alerts = first pass + 2 repeats.
        Assert.Equal(1, afterFirst.RemainingAlerts);
        Assert.Null(afterFirst.CompletedAt);
        Assert.Equal(0, afterFirst.Attempts); // a repeat is not a failed attempt
        AssertNear(afterFirst.NextAttemptAt, TimeSpan.FromSeconds(10));
        Assert.Single(_fixture.Push.Calls);

        // The next alert is 10 s away, so an immediate pass sends nothing.
        await _fixture.Queue.ProcessDueAsync(CancellationToken.None);
        Assert.Single(_fixture.Push.Calls);

        await MakeDueAsync(afterFirst.Id);
        await _fixture.Queue.ProcessDueAsync(CancellationToken.None);

        await MakeDueAsync(afterFirst.Id);
        await _fixture.Queue.ProcessDueAsync(CancellationToken.None);

        var finished = await ReadAsync(orderId);
        Assert.Equal(0, finished.RemainingAlerts);
        Assert.NotNull(finished.CompletedAt);
        Assert.Equal(3, _fixture.Push.Calls.Count);
        Assert.All(_fixture.Push.Calls, call => Assert.Equal(orderId, call.OrderId));
    }

    [Fact]
    public async Task ProcessDueAsync_WhenNoCustomerIsSubscribed_CompletesWithoutRetrying()
    {
        var orderId = Guid.NewGuid();
        await _fixture.Queue.EnqueueOrderAsync(orderId, ReadyAlert, alerts: 5);

        // Nobody has enabled notifications for this order: there is nothing to
        // retry, so the job is done rather than rescheduled.
        _fixture.Push.Result = PushDeliveryResult.Nothing;

        await _fixture.Queue.ProcessDueAsync(CancellationToken.None);

        var item = await ReadAsync(orderId);
        Assert.NotNull(item.CompletedAt);
        Assert.Equal(4, item.RemainingAlerts);
        Assert.Equal(0, item.Attempts);
    }

    [Fact]
    public async Task ProcessDueAsync_RetriesATransientFailureWithBackoff()
    {
        var orderId = Guid.NewGuid();
        await _fixture.Queue.EnqueueOrderAsync(orderId, ReadyAlert);

        // The push service answered with an error that is worth retrying (e.g. 503).
        _fixture.Push.Result = new PushDeliveryResult(Sent: 0, Failed: 1, Removed: 0, Retryable: true);

        await _fixture.Queue.ProcessDueAsync(CancellationToken.None);

        var item = await ReadAsync(orderId);
        Assert.Equal(1, item.Attempts);
        Assert.Null(item.CompletedAt);
        Assert.Contains("1 device", item.LastError);
        AssertNear(item.NextAttemptAt, TimeSpan.FromSeconds(10));
    }

    [Fact]
    public async Task ProcessDueAsync_GivesUpAfterTheMaximumNumberOfAttempts()
    {
        var orderId = Guid.NewGuid();
        await _fixture.Queue.EnqueueOrderAsync(orderId, ReadyAlert);
        _fixture.Push.Result = new PushDeliveryResult(Sent: 0, Failed: 1, Removed: 0, Retryable: true);

        PushOutboxItem item = default!;
        for (var attempt = 1; attempt <= 5; attempt++)
        {
            await MakeDueAsync(await SingleIdAsync(orderId));
            await _fixture.Queue.ProcessDueAsync(CancellationToken.None);
            item = await ReadAsync(orderId);
        }

        Assert.NotNull(item.CompletedAt);
        Assert.Contains("Gave up after 5 attempt", item.LastError);
        Assert.Equal(5, _fixture.Push.Calls.Count);
    }

    [Fact]
    public async Task ProcessDueAsync_IgnoresWorkTheCustomerAlreadyAcknowledged()
    {
        await using (var context = _fixture.CreateContext())
        {
            context.PushOutbox.Add(new PushOutboxItem
            {
                OrderId = Guid.NewGuid(),
                Title = ReadyAlert.Title,
                Body = ReadyAlert.Body,
                Url = ReadyAlert.Url,
                Tag = ReadyAlert.Tag,
                RemainingAlerts = 3,
                CompletedAt = DateTime.UtcNow,
                AcknowledgedAt = DateTime.UtcNow
            });
            await context.SaveChangesAsync();
        }

        await _fixture.Queue.ProcessDueAsync(CancellationToken.None);
        Assert.Empty(_fixture.Push.Calls);
    }

    [Fact]
    public async Task ProcessDueAsync_KeepsEveryLanguageThroughTheOutbox()
    {
        var orderId = Guid.NewGuid();
        var payload = new PushPayload(
            "Order #1 is ready",
            "Your order is ready for pickup.",
            "/order/token-1",
            "order-ready-1",
            new Dictionary<string, PushText>
            {
                ["fr"] = new("Commande n° 1 prête", "Votre commande est prête à retirer."),
                ["ar"] = new("الطلب رقم 1 جاهز", "طلبك جاهز للاستلام.")
            });

        await _fixture.Queue.EnqueueOrderAsync(orderId, payload);
        await _fixture.Queue.ProcessDueAsync(CancellationToken.None);

        var delivered = Assert.Single(_fixture.Push.Calls).Payload;

        Assert.Equal("Commande n° 1 prête", delivered.For("fr").Title);
        Assert.Equal("Votre commande est prête à retirer.", delivered.For("fr").Body);
        Assert.Equal("الطلب رقم 1 جاهز", delivered.For("ar").Title);
        Assert.Equal("طلبك جاهز للاستلام.", delivered.For("ar").Body);
        Assert.Equal("Order #1 is ready", delivered.For("en").Title);
        Assert.Equal("Order #1 is ready", delivered.For(null).Title);
    }

    [Fact]
    public async Task ProcessDueAsync_RecoversARowLeftClaimedByAnInterruptedWorker()
    {
        var orderId = Guid.NewGuid();

        await using (var context = _fixture.CreateContext())
        {
            // A worker claimed the batch and died before finishing: the row sits
            // with NextAttemptAt two minutes in the future (the claim window).
            context.PushOutbox.Add(new PushOutboxItem
            {
                OrderId = orderId,
                Title = ReadyAlert.Title,
                Body = ReadyAlert.Body,
                Url = ReadyAlert.Url,
                Tag = ReadyAlert.Tag,
                NextAttemptAt = DateTime.UtcNow.AddMinutes(2)
            });
            await context.SaveChangesAsync();
        }

        // Nobody else is alive to release the claim, so the pass leaves it alone.
        Assert.False(await _fixture.Queue.ProcessDueAsync(CancellationToken.None));
        Assert.Empty(_fixture.Push.Calls);

        // After the claim window the same row is picked up and delivered.
        var item = await ReadAsync(orderId);
        await MakeDueAsync(item.Id);

        await _fixture.Queue.ProcessDueAsync(CancellationToken.None);

        var delivered = await ReadAsync(orderId);
        Assert.NotNull(delivered.CompletedAt);
        Assert.Single(_fixture.Push.Calls);
    }

    // ── Helpers ─────────────────────────────────────────────────────

    private async Task<PushOutboxItem> ReadAsync(Guid orderId)
    {
        await using var context = _fixture.CreateContext();
        return await context.PushOutbox
            .AsNoTracking()
            .SingleAsync(item => item.OrderId == orderId);
    }

    private async Task<Guid> SingleIdAsync(Guid orderId)
    {
        await using var context = _fixture.CreateContext();
        return await context.PushOutbox
            .Where(item => item.OrderId == orderId)
            .Select(item => item.Id)
            .SingleAsync();
    }

    /// <summary>Pretends the 20 s/backoff wait has passed.</summary>
    private async Task MakeDueAsync(Guid id)
    {
        await using var context = _fixture.CreateContext();
        await context.PushOutbox
            .Where(item => item.Id == id)
            .ExecuteUpdateAsync(setters =>
                setters.SetProperty(item => item.NextAttemptAt, DateTime.UtcNow.AddSeconds(-1)));
    }

    private static void AssertNear(DateTime actual, TimeSpan expected)
    {
        var delta = actual - DateTime.UtcNow;
        var tolerance = TimeSpan.FromSeconds(3);

        Assert.InRange(delta, expected - tolerance, expected + tolerance);
    }
}
