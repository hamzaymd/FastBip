using FastBip.DTOs.Order;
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

    public PublicStoreController(IOrderService orderService)
    {
        _orderService = orderService;
    }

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
    public async Task<IActionResult> GetOrder(Guid storeId, string orderNumber)
    {
        var order = await _orderService.GetLatestOrderAsync(storeId, orderNumber);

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
}
