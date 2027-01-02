using System.Diagnostics.Metrics;
using FastBip.Observability;
using Xunit;

namespace FastBip.Tests.Unit;

/// <summary>
/// Monitoring for HTTP 429: every rejected request counts in the meter with
/// low-cardinality tags only (policy and route template).
/// </summary>
public sealed class RateLimitMonitoringTests
{
    [Fact]
    public void Record_IncrementsTheRejectedCounter_WithPolicyAndRouteOnly()
    {
        var measurements = new List<(long Value, Dictionary<string, object?> Tags)>();

        using var listener = new MeterListener();
        listener.InstrumentPublished = (instrument, meterListener) =>
        {
            if (instrument.Meter.Name == RateLimitMetrics.MeterName
                && instrument.Name == RateLimitMetrics.CounterName)
            {
                meterListener.EnableMeasurementEvents(instrument);
            }
        };
        listener.SetMeasurementEventCallback<long>((_, value, tags, _) =>
        {
            var map = new Dictionary<string, object?>();
            foreach (var pair in tags) map[pair.Key] = pair.Value;
            measurements.Add((value, map));
        });
        listener.Start();

        RateLimitMetrics.Record("public", "api/public/orders/{token}/ack");

        Assert.Contains(measurements, item =>
            item.Value == 1
            && Equals(item.Tags["policy"], "public")
            && Equals(item.Tags["route"], "api/public/orders/{token}/ack")
            && item.Tags.Count == 2);

        RateLimitMetrics.Record("", "");

        Assert.Contains(measurements, item =>
            Equals(item.Tags["policy"], "unknown")
            && Equals(item.Tags["route"], "unknown"));
    }
}
