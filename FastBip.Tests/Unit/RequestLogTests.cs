using FastBip.Observability;
using Xunit;

namespace FastBip.Tests.Unit;

/// <summary>
/// Customer order tokens travel in the request path. The request log must never
/// contain the raw token (Phase 2 finding F-02).
/// </summary>
public sealed class RequestLogTests
{
    [Theory]
    [InlineData("/api/public/orders/abc123", "/api/public/orders/***")]
    [InlineData("/api/public/orders/abc123/ack", "/api/public/orders/***/ack")]
    [InlineData("/api/public/orders/abc123/subscribe", "/api/public/orders/***/subscribe")]
    [InlineData("/API/Public/Orders/abc123/ACK", "/API/Public/Orders/***/ACK")]
    public void CustomerOrderToken_IsMaskedInLoggedPath(string path, string expected)
    {
        Assert.Equal(expected, RequestContextMiddleware.SafePath(path));
    }

    [Theory]
    [InlineData("/api/public/stores/11111111-1111-1111-1111-111111111111/orders")]
    [InlineData("/api/orders")]
    [InlineData("/health")]
    [InlineData(null)]
    public void OtherPaths_AreUnchanged(string? path)
    {
        Assert.Equal(path ?? string.Empty, RequestContextMiddleware.SafePath(path));
    }
}
