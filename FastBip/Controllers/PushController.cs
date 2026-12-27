
using System.Security.Claims;
using FastBip.DTOs.Push;
using FastBip.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace FastBip.Controllers;

[ApiController]
[Route("api/push")]
[Authorize]
public class PushController : ControllerBase
{
    private readonly IPushNotificationService _push;
    private readonly ILogger<PushController> _logger;

    public PushController(
        IPushNotificationService push,
        ILogger<PushController> logger)
    {
        _push = push;
        _logger = logger;
    }

    private static string EndpointHost(string endpoint) =>
        Uri.TryCreate(endpoint, UriKind.Absolute, out var uri)
            ? uri.Host
            : "invalid";

    [HttpGet("key")]
    [AllowAnonymous]
    public IActionResult GetKey() =>
        Ok(new PushPublicKeyDTO
        {
            PublicKey = _push.IsConfigured
                ? _push.PublicKey
                : string.Empty,
            Enabled = _push.IsConfigured
        });

    // Staff (Employee) accounts get no notifications, so they cannot register a
    // device or read push status. They also do not see the notification bar.
    [HttpGet("status")]
    [Authorize(Roles = "Admin,Client")]
    public async Task<IActionResult> GetStatus()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (string.IsNullOrEmpty(userId))
            return Unauthorized();

        return Ok(await _push.GetStatusAsync(userId));
    }

    [HttpPost("subscribe")]
    [Authorize(Roles = "Admin,Client")]
    public async Task<IActionResult> Subscribe(
        [FromBody] PushSubscriptionDTO dto)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (string.IsNullOrEmpty(userId))
            return Unauthorized();

        if (!_push.IsConfigured)
        {
            return StatusCode(
                StatusCodes.Status503ServiceUnavailable,
                new
                {
                    message = "Push notifications are not configured on the server."
                });
        }

        try
        {
            await _push.SubscribeAsync(userId, dto);
        }
        catch (ArgumentException exception)
        {
            return BadRequest(new { message = exception.Message });
        }

        _logger.LogInformation(
            "Push device registered for user {UserId} via {Host}.",
            userId,
            EndpointHost(dto.Endpoint));

        return Ok(new
        {
            message = "Notifications enabled on this device."
        });
    }

    [HttpDelete("subscribe")]
    public async Task<IActionResult> Unsubscribe(
        [FromBody] PushUnsubscribeDTO dto)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (string.IsNullOrEmpty(userId))
            return Unauthorized();

        await _push.UnsubscribeAsync(userId, dto.Endpoint);

        _logger.LogInformation(
            "Push device removed for user {UserId} via {Host}.",
            userId,
            EndpointHost(dto.Endpoint));

        return Ok(new
        {
            message = "Notifications disabled on this device."
        });
    }

    // A push endpoint identifies one browser and is already held by that browser
    // (customer devices have no account). This only changes the language of
    // future alerts for that device.
    [HttpPut("language")]
    [AllowAnonymous]
    [EnableRateLimiting("public")]
    public async Task<IActionResult> UpdateLanguage([FromBody] PushLanguageDTO dto)
    {
        await _push.UpdateLanguageAsync(dto.Endpoint, dto.Language);
        return NoContent();
    }

    // Only the Profile page sends test notifications; staff only use the status bar.
    [HttpPost("test")]
    [Authorize(Roles = "Admin,Client")]
    public async Task<IActionResult> SendTest()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (string.IsNullOrEmpty(userId))
            return Unauthorized();

        if (!_push.IsConfigured)
        {
            return StatusCode(
                StatusCodes.Status503ServiceUnavailable,
                new
                {
                    message = "Push notifications are not configured on the server."
                });
        }

        var sent = await _push.SendToUserAsync(
            userId,
            new PushPayload(
                "FastBip notifications",
                "Push notifications work on this device.",
                "/orders",
                "fastbip-test",
                new Dictionary<string, PushText>
                {
                    [PushLanguages.French] = new(
                        "Notifications FastBip",
                        "Les notifications push fonctionnent sur cet appareil."),
                    [PushLanguages.Arabic] = new(
                        "إشعارات FastBip",
                        "الإشعارات تعمل على هذا الجهاز.")
                }));

        _logger.LogInformation(
            "Test notification accepted by {Sent} device(s).",
            sent);

        return Ok(new { sent });
    }
}
