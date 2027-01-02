using System.Diagnostics.Metrics;

namespace FastBip.Observability;

/// <summary>
/// Monitoring for rejected requests (HTTP 429). Every rejection is logged as a
/// warning by the rate limiter and counted here. The counter keeps only
/// low-cardinality tags (policy and route template), so a spike is easy to
/// alert on; the per-request details stay in the log line.
/// </summary>
public static class RateLimitMetrics
{
    public const string MeterName = "FastBip.RateLimit";
    public const string CounterName = "fastbip.rate_limit.rejected";

    private static readonly Meter Meter = new(MeterName);

    private static readonly Counter<long> Rejected =
        Meter.CreateCounter<long>(
            CounterName,
            unit: "{request}",
            description: "Requests rejected by a rate limit policy (HTTP 429).");

    public static void Record(string policy, string? routeTemplate)
    {
        Rejected.Add(
            1,
            new KeyValuePair<string, object?>(
                "policy",
                string.IsNullOrEmpty(policy) ? "unknown" : policy),
            new KeyValuePair<string, object?>(
                "route",
                string.IsNullOrEmpty(routeTemplate) ? "unknown" : routeTemplate));
    }
}
