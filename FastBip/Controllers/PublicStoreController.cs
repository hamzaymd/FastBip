using FastBip.DTOs.Order;
using FastBip.DTOs.Push;
using FastBip.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace FastBip.Controllers;

/// <summary>
/// Public endpoints behind the permanent QR code on a table or counter.
/// The QR code only names the store: the customer types the order number in
/// and sees the live status. No token and no account are involved.
/// </summary>
[ApiController]
[Route("api/public/stores")]
public class PublicStoreController : ControllerBase
{
    private readonly IOrderService _orderService;
    private readonly IStoreService _storeService;
    private readonly IPushNotificationService _push;
    private readonly ITenantService _tenantService;
    private readonly ILogger<PublicStoreController> _logger;

    public PublicStoreController(
        IOrderService orderService,
        IStoreService storeService,
        IPushNotificationService push,
        ITenantService tenantService,
        ILogger<PublicStoreController> logger)
    {
        _orderService = orderService;
        _storeService = storeService;
        _push = push;
        _tenantService = tenantService;
        _logger = logger;
    }

    /// <summary>Store name and workspace behind the public order board.</summary>
    [HttpGet("{storeId:guid}")]
    [AllowAnonymous]
    [EnableRateLimiting("public")]
    public async Task<IActionResult> GetStore(Guid storeId)
    {
        var store = await _storeService.GetPublicStoreAsync(storeId);
        return store is null ? NotFound() : Ok(store);
    }

    /// <summary>Workspace name and logo behind the permanent QR page.</summary>
    [HttpGet("{storeId:guid}/branding")]
    [AllowAnonymous]
    [EnableRateLimiting("public")]
    public async Task<IActionResult> GetBranding(Guid storeId)
    {
        var branding = await _tenantService.GetStoreBrandingAsync(storeId);
        return branding is null ? NotFound() : Ok(branding);
    }

    private static string EndpointHost(string endpoint) =>
        Uri.TryCreate(endpoint, UriKind.Absolute, out var uri)
            ? uri.Host
            : "invalid";

    /// <summary>Numbers with a live order at the store, for the permanent QR page.</summary>
    [HttpGet("{storeId:guid}/orders")]
    [AllowAnonymous]
    [EnableRateLimiting("public")]
    public async Task<IActionResult> GetLiveOrders(Guid storeId)
    {
        var orders = await _orderService.GetPublicStoreOrdersAsync(storeId);

        return Ok(orders);
    }

    /// <summary>Status of one live order number, found from the permanent QR code.</summary>
    [HttpGet("{storeId:guid}/orders/{orderNumber}")]
    [AllowAnonymous]
    [EnableRateLimiting("public")]
    public async Task<IActionResult> GetOrder(
        Guid storeId,
        string orderNumber,
        [FromQuery] string? key = null)
    {
        var order = await _orderService.GetLatestOrderAsync(storeId, orderNumber, key);

        if (order is null)
            return NotFound(new { message = "Order not found or expired." });

        return Ok(order);
    }

    /// <summary>The customer saw the Ready status: stop the repeated alerts.</summary>
    [HttpPost("{storeId:guid}/orders/{orderNumber}/ack")]
    [AllowAnonymous]
    [EnableRateLimiting("public")]
    public async Task<IActionResult> Acknowledge(
        Guid storeId,
        string orderNumber,
        [FromQuery] string? key)
    {
        await _orderService.AcknowledgeOrderNumberAsync(storeId, orderNumber, key);

        return NoContent();
    }

    /// <summary>
    /// The customer pressed "Notify me" on the permanent QR page. The order key
    /// from the lookup proves this number belongs to that live order.
    /// </summary>
    [HttpPost("{storeId:guid}/orders/{orderNumber}/subscribe")]
    [AllowAnonymous]
    [EnableRateLimiting("public")]
    public async Task<IActionResult> Subscribe(
        Guid storeId,
        string orderNumber,
        [FromQuery] string? key,
        [FromBody] PushSubscriptionDTO dto)
    {
        var orderId = await _orderService.GetActiveOrderIdByNumberAsync(
            storeId,
            orderNumber,
            key);

        if (orderId is null)
            return NotFound(new { message = "Order not found or expired." });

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

    [HttpDelete("{storeId:guid}/orders/{orderNumber}/subscribe")]
    [AllowAnonymous]
    [EnableRateLimiting("public")]
    public async Task<IActionResult> Unsubscribe(
        Guid storeId,
        string orderNumber,
        [FromQuery] string? key,
        [FromBody] PushUnsubscribeDTO dto)
    {
        var orderId = await _orderService.GetActiveOrderIdByNumberAsync(
            storeId,
            orderNumber,
            key);

        if (orderId is null)
            return NotFound(new { message = "Order not found or expired." });

        await _push.UnsubscribeOrderAsync(orderId.Value, dto.Endpoint);

        return Ok(new
        {
            message = "This device will not be notified about this order."
        });
    }
}
