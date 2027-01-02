using System.Security.Claims;
using System.Text.Json;
using FastBip.DTOs.Order;
using FastBip.Errors;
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
    private readonly IStoreEventBus _storeEvents;

    public OrderController(IOrderService orderService, IStoreEventBus storeEvents)
    {
        _orderService = orderService;
        _storeEvents = storeEvents;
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

        var availability = await _orderService.GetAvailableNumbersAsync(
            storeId.Value, userId, User.IsInRole("Admin"));

        return Ok(availability);
    }

    // GET: api/orders/events?storeId=...  (Server-Sent Events)
    // Sends one "orders" event for every order change at the store, so the
    // order board and the kitchen update without waiting for the next poll.
    // The same access check as the order list runs first: an employee only
    // hears the stores they are assigned to.
    [HttpGet("events")]
    public async Task StreamEvents([FromQuery] Guid? storeId, CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            Response.StatusCode = StatusCodes.Status401Unauthorized;
            return;
        }

        if (storeId is null)
        {
            Response.StatusCode = StatusCodes.Status400BadRequest;
            return;
        }

        try
        {
            await _orderService.GetAvailableNumbersAsync(
                storeId.Value, userId, User.IsInRole("Admin"));
        }
        catch (NotFoundException)
        {
            Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        Response.StatusCode = StatusCodes.Status200OK;
        Response.ContentType = "text/event-stream; charset=utf-8";
        Response.Headers.CacheControl = "no-cache, no-transform";
        // nginx must pass each event through at once, not buffer the stream.
        Response.Headers["X-Accel-Buffering"] = "no";

        using var subscription = _storeEvents.Subscribe(storeId.Value);

        try
        {
            await Response.WriteAsync(": connected\n\n", cancellationToken);
            await Response.Body.FlushAsync(cancellationToken);

            while (!cancellationToken.IsCancellationRequested)
            {
                using var wait = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                wait.CancelAfter(TimeSpan.FromSeconds(20));

                bool hasData;
                try
                {
                    hasData = await subscription.Reader.WaitToReadAsync(wait.Token);
                }
                catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
                {
                    // Keep-alive comment so a proxy does not close an idle stream.
                    await Response.WriteAsync(": ping\n\n", cancellationToken);
                    await Response.Body.FlushAsync(cancellationToken);
                    continue;
                }

                if (!hasData)
                    break;

                while (subscription.Reader.TryRead(out var storeEvent))
                {
                    var json = JsonSerializer.Serialize(new
                    {
                        kind = storeEvent.Kind,
                        orderNumber = storeEvent.OrderNumber,
                        status = storeEvent.Status
                    });

                    await Response.WriteAsync($"event: orders\ndata: {json}\n\n", cancellationToken);
                }

                await Response.Body.FlushAsync(cancellationToken);
            }
        }
        catch (OperationCanceledException)
        {
            // The page closed or the browser went away.
        }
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
