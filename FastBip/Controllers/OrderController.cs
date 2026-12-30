using System.Security.Claims;
using FastBip.DTOs.Order;
using FastBip.Models;
using FastBip.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FastBip.Controllers;

[ApiController]
[Route("api/orders")]
[Authorize(Roles = "Admin,Client,Employee")]
public class OrderController : ControllerBase
{
    private readonly IOrderService _orderService;

    public OrderController(IOrderService orderService)
    {
        _orderService = orderService;
    }

    // GET: api/orders?storeId=...
    [HttpGet]
    public async Task<IActionResult> GetOrders([FromQuery] Guid? storeId)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Unauthorized();

        if (storeId is null)
            return BadRequest(new { message = "storeId is required." });

        // A store outside the caller's workspace surfaces as NotFoundException,
        // which the shared middleware renders as a 404.
        var orders = await _orderService.GetOrdersAsync(
            storeId.Value, userId, User.IsInRole("Admin"));

        return Ok(orders);
    }

    // GET: api/orders/available?storeId=...
    [HttpGet("available")]
    public async Task<IActionResult> GetAvailableNumbers([FromQuery] Guid? storeId)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Unauthorized();

        if (storeId is null)
            return BadRequest(new { message = "storeId is required." });

        var numbers = await _orderService.GetAvailableNumbersAsync(
            storeId.Value, userId, User.IsInRole("Admin"));

        return Ok(numbers);
    }

    // POST: api/orders
    [HttpPost]
    public async Task<IActionResult> CreateOrder([FromBody] CreateOrderDTO dto)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Unauthorized();

        // Validation, plan limits, duplicate numbers and suspension throw typed
        // exceptions; the middleware maps them to 400/404/409 ProblemDetails.
        var result = await _orderService.CreateOrderAsync(
            dto, userId, User.IsInRole("Admin"));

        return Ok(result);
    }

    // PATCH: api/orders/{id}/preparing
    [HttpPatch("{id:guid}/preparing")]
    public Task<IActionResult> MarkPreparing(Guid id) =>
        ChangeStatus(id, OrderStatus.Preparing);

    // PATCH: api/orders/{id}/ready
    [HttpPatch("{id:guid}/ready")]
    public Task<IActionResult> MarkReady(Guid id) =>
        ChangeStatus(id, OrderStatus.Ready);

    // POST: api/orders/ready  body: { "orderIds": ["…", "…"] }
    // One line per order: a bad id never stops the others.
    [HttpPost("ready")]
    public async Task<IActionResult> MarkManyReady([FromBody] MarkReadyBulkDTO dto)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Unauthorized();

        var results = await _orderService.MarkReadyBulkAsync(
            dto.OrderIds ?? [], userId, User.IsInRole("Admin"));

        return Ok(results);
    }

    // POST: api/orders/{id}/reminder
    // One extra "order is ready" alert to the customer devices of this order.
    [HttpPost("{id:guid}/reminder")]
    public async Task<IActionResult> SendReminder(Guid id)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Unauthorized();

        var result = await _orderService.SendReminderAsync(
            id, userId, User.IsInRole("Admin"));

        if (result is null)
            return NotFound(new { message = "Order not found." });

        return Ok(result);
    }

    // PATCH: api/orders/{id}/complete
    [HttpPatch("{id:guid}/complete")]
    public Task<IActionResult> MarkCompleted(Guid id) =>
        ChangeStatus(id, OrderStatus.Completed);

    // PATCH: api/orders/{id}/cancel
    [HttpPatch("{id:guid}/cancel")]
    public Task<IActionResult> CancelOrder(Guid id) =>
        ChangeStatus(id, OrderStatus.Cancelled);

    private async Task<IActionResult> ChangeStatus(Guid id, OrderStatus target)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Unauthorized();

        var order = await _orderService.ChangeStatusAsync(
            id, target, userId, User.IsInRole("Admin"));

        // Null means "not found, or not yours": both answer 404 so a caller
        // cannot probe other workspaces.
        if (order is null)
            return NotFound(new { message = "Order not found." });

        return Ok(order);
    }
}
