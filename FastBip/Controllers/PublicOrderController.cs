
using FastBip.DTOs.Push;
using FastBip.Errors;
using FastBip.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace FastBip.Controllers;

// Public customer tracking endpoint.
[ApiController]
[Route("api/public/orders")]
public class PublicOrderController : ControllerBase
{
    private readonly IOrderService _orderService;
    private readonly IPushNotificationService _push;
    private readonly ILogger<PublicOrderController> _logger;

    public PublicOrderController(
        IOrderService orderService,
        IPushNotificationService push,
        ILogger<PublicOrderController> logger)
    {
        _orderService = orderService;
        _push = push;
        _logger = logger;
    }

    private static string EndpointHost(string endpoint) =>
        Uri.TryCreate(endpoint, UriKind.Absolute, out var uri)
            ? uri.Host
            : "invalid";

    [HttpGet("{token}")]
    [AllowAnonymous]
    [EnableRateLimiting("public")]
    public async Task<IActionResult> GetOrder(string token)
    {
        var order = await _orderService.GetOrderByTokenAsync(token);

        if (order == null)
            throw new NotFoundException("Order not found or expired.");

        return Ok(order);
    }

    [HttpPost("{token}/subscribe")]
    [AllowAnonymous]
    [EnableRateLimiting("public")]
    public async Task<IActionResult> Subscribe(
        string token,
        [FromBody] PushSubscriptionDTO dto)
    {
        var orderId = await _orderService.GetActiveOrderIdAsync(token);

        if (orderId is null)
            throw new NotFoundException("Order not found or expired.");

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
            await _push.SubscribeOrderAsync(orderId.Value, dto);
        }
        catch (ArgumentException exception)
        {
            return BadRequest(new { message = exception.Message });
        }

        _logger.LogInformation(
            "Customer device registered for order {OrderId} via {Host}.",
            orderId,
            EndpointHost(dto.Endpoint));

        return Ok(new
        {
            message = "You will be notified when this order is ready."
        });
    }

    [HttpDelete("{token}/subscribe")]
    [AllowAnonymous]
    [EnableRateLimiting("public")]
    public async Task<IActionResult> Unsubscribe(
        string token,
        [FromBody] PushUnsubscribeDTO dto)
    {
        var orderId = await _orderService.GetActiveOrderIdAsync(token);

        if (orderId is null)
            throw new NotFoundException("Order not found or expired.");

        await _push.UnsubscribeOrderAsync(orderId.Value, dto.Endpoint);

        return Ok(new
        {
            message = "This device will not be notified about this order."
        });
    }

    [HttpPost("{token}/ack")]
    [AllowAnonymous]
    [EnableRateLimiting("public")]
    public async Task<IActionResult> Acknowledge(string token)
    {
        var orderId = await _orderService.GetActiveOrderIdAsync(token);

        if (orderId is not null)
            await _orderService.AcknowledgeOrderPushAsync(orderId.Value);

        return NoContent();
    }
}
