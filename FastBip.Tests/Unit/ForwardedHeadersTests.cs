using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace FastBip.Tests.Unit;

/// <summary>
/// Only the direct reverse proxy is trusted for X-Forwarded-* (Phase 2 finding
/// F-03). With nginx, the client's own value stays on the left and the proxy
/// appends the real peer on the right. The middleware must keep the real peer.
/// </summary>
public sealed class ForwardedHeadersTests
{
    [Fact]
    public async Task SpoofedLeftmostForwardedIp_IsIgnored()
    {
        var options = new ForwardedHeadersOptions();
        FastBip.Program.ConfigureForwardedHeaders(options);

        Assert.Equal(1, options.ForwardLimit);

        var middleware = new ForwardedHeadersMiddleware(
            _ => Task.CompletedTask,
            NullLoggerFactory.Instance,
            Options.Create(options));

        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.Parse("10.0.0.2");
        // The client sent "1.2.3.4" itself; the proxy appended the real peer.
        context.Request.Headers["X-Forwarded-For"] = "1.2.3.4, 203.0.113.9";
        context.Request.Headers["X-Forwarded-Proto"] = "https";

        await middleware.Invoke(context);

        Assert.Equal(IPAddress.Parse("203.0.113.9"), context.Connection.RemoteIpAddress);
        Assert.Equal("https", context.Request.Scheme);
    }
}
