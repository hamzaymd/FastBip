using FastBip.DTOs.Store;
using FastBip.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace FastBip.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class StoresController : ControllerBase
{
    private readonly IStoreService _storeService;

    public StoresController(IStoreService storeService) => _storeService = storeService;

    [HttpGet]
    public async Task<IActionResult> GetMine()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Unauthorized();

        return Ok(await _storeService.GetForUserAsync(userId));
    }

    [HttpGet("{id:guid}")]
    [Authorize(Roles = "Admin,Client")]
    public async Task<IActionResult> GetById(Guid id)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Unauthorized();

        var store = await _storeService.GetByIdAsync(id, userId, User.IsInRole("Admin"));
        return store is null ? NotFound() : Ok(store);
    }

    [HttpPost]
    [Authorize(Roles = "Admin,Client")]
    public async Task<IActionResult> Create([FromBody] CreateStoreDTO dto)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Unauthorized();

        // Plan limits and a suspended subscription throw BadRequestException from
        // the service; no local translation is needed here.
        var store = await _storeService.CreateForUserAsync(userId, dto);

        return store is null
            ? BadRequest(new { message = "You must belong to a tenant before creating stores." })
            : CreatedAtAction(nameof(GetById), new { id = store.Id }, store);
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Roles = "Admin,Client")]
    public async Task<IActionResult> Delete(Guid id)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Unauthorized();

        var ok = await _storeService.DeleteAsync(id, userId, User.IsInRole("Admin"));
        return ok ? NoContent() : NotFound();
    }

    // ─── Employees ───────────────────────────────────────────────

    [HttpGet("{id:guid}/employees")]
    [Authorize(Roles = "Admin,Client")]
    public async Task<IActionResult> GetEmployees(Guid id)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Unauthorized();

        var employees = await _storeService.GetEmployeesAsync(id, userId, User.IsInRole("Admin"));
        return employees is null ? NotFound() : Ok(employees);
    }

    [HttpPost("{id:guid}/employees")]
    [Authorize(Roles = "Admin,Client")]
    public async Task<IActionResult> AddEmployee(Guid id, [FromBody] AddStoreEmployeeDTO dto)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Unauthorized();

        // Unknown store or account → 404, wrong workspace or plan limit → 400,
        // all decided by the service and rendered by the middleware.
        var employee = await _storeService.AddEmployeeAsync(
            id, dto, userId, User.IsInRole("Admin"));

        return Ok(employee);
    }

    [HttpDelete("{id:guid}/employees/{employeeUserId}")]
    [Authorize(Roles = "Admin,Client")]
    public async Task<IActionResult> RemoveEmployee(Guid id, string employeeUserId)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Unauthorized();

        var ok = await _storeService.RemoveEmployeeAsync(
            id, employeeUserId, userId, User.IsInRole("Admin"));

        return ok ? NoContent() : NotFound();
    }
}