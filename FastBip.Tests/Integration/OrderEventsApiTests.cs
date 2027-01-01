using System.Net;
using FastBip.Tests.Infrastructure;
using Xunit;

namespace FastBip.Tests.Integration;

/// <summary>The staff real-time stream is private: no token means no stream.</summary>
public sealed class OrderEventsApiTests : IClassFixture<FastBipApiFactory>
{
    private readonly HttpClient _client;

    public OrderEventsApiTests(FastBipApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Events_WithoutToken_Returns401()
    {
        var response = await _client.GetAsync($"/api/orders/events?storeId={Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
