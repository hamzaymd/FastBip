using System.Reflection;
using FastBip.Controllers;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Xunit;

namespace FastBip.Tests.Unit;

/// <summary>
/// Guards the P0 hardening of public endpoints (Phase 2 findings F-01, F-09).
/// </summary>
public sealed class PublicEndpointHardeningTests
{
    [Fact]
    public void StoreBoard_HasPublicRateLimit()
    {
        var method = typeof(PublicStoreController)
            .GetMethod(nameof(PublicStoreController.GetLiveOrders));

        var attribute = method!.GetCustomAttribute<EnableRateLimitingAttribute>();

        Assert.NotNull(attribute);
        Assert.Equal("public", attribute!.PolicyName);
    }

    [Theory]
    [InlineData("/push-test.html", true)]
    [InlineData("/PUSH-TEST.HTML", true)]
    [InlineData("/push-test.html/", true)]
    [InlineData("/push-test.html.bak", false)]
    [InlineData("/index.html", false)]
    [InlineData("/sw.js", false)]
    public void PushDiagnosticsPath_IsDetected(string path, bool expected)
    {
        Assert.Equal(expected, FastBip.Program.IsBlockedDiagnosticsPath(new PathString(path)));
    }
}
