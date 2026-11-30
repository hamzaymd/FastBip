using System.Security.Claims;
using FastBip.DTOs.Push;
using FastBip.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FastBip.Controllers;

[ApiController]
[Route("api/push")]
[Authorize]
public class PushController : ControllerBase
{
    private readonly IPushNotificationService _push;
    private readonly ILogger<PushController> _logger;

    public PushController(IPushNotificationService push, ILogger<PushController> logger)
    {
        _push = push;
        _logger = logger;
    }

    /// <summary>Host only: the endpoint path identifies the device, we only need the service.</summary>
    private static string EndpointHost(string endpoint) =>
        Uri.TryCreate(endpoint, UriKind.Absolute, out var uri) ? uri.Host : "invalid";

    // GET: api/push/key — the VAPID public key the browser subscribes with.
    [HttpGet("key")]
    [AllowAnonymous]
    public IActionResult GetKey() =>
        Ok(new PushPublicKeyDTO
        {
            PublicKey = _push.IsConfigured ? _push.PublicKey : string.Empty,
            Enabled = _push.IsConfigured
        });

    // GET: api/push/status — delivery health for the caller's devices.
    [HttpGet("status")]
    public async Task<IActionResult> GetStatus()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Unauthorized();

        return Ok(await _push.GetStatusAsync(userId));
    }

    // POST: api/push/subscribe
    [HttpPost("subscribe")]
    public async Task<IActionResult> Subscribe([FromBody] PushSubscriptionDTO dto)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Unauthorized();

        if (!_push.IsConfigured)
        {
            return StatusCode(
                StatusCodes.Status503ServiceUnavailable,
                new { message = "Push notifications are not configured on the server." });
        }

        await _push.SubscribeAsync(userId, dto);

        _logger.LogInformation(
            "Push device registered for user {UserId} via {Host}.",
            userId,
            EndpointHost(dto.Endpoint));

        return Ok(new { message = "Notifications enabled on this device." });
    }

    // DELETE: api/push/subscribe
    [HttpDelete("subscribe")]
    public async Task<IActionResult> Unsubscribe([FromBody] PushUnsubscribeDTO dto)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Unauthorized();

        await _push.UnsubscribeAsync(userId, dto.Endpoint);

        _logger.LogInformation(
            "Push device removed for user {UserId} via {Host}.",
            userId,
            EndpointHost(dto.Endpoint));

        return Ok(new { message = "Notifications disabled on this device." });
    }

    // POST: api/push/test — sends to the caller's devices.
    [HttpPost("test")]
    public async Task<IActionResult> SendTest()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Unauthorized();

        if (!_push.IsConfigured)
        {
            return StatusCode(
                StatusCodes.Status503ServiceUnavailable,
                new { message = "Push notifications are not configured on the server." });
        }

        var sent = await _push.SendToUserAsync(
            userId,
            new PushPayload(
                "FastBip notifications",
                "Push notifications work on this device.",
                "/orders",
                "fastbip-test"));

        _logger.LogInformation("Test notification accepted by {Sent} device(s).", sent);

        return Ok(new { sent });
    }
}
