using FastBip.DTOs.Tenant;
using FastBip.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace FastBip.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class TenantsController : ControllerBase
{
    private readonly ITenantService _tenantService;

    public TenantsController(ITenantService tenantService) => _tenantService = tenantService;

    // ─── Admin: list all ─────────────────────────────────────────
    [HttpGet]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> GetAll() =>
        Ok(await _tenantService.GetAllTenantsAsync());

    [HttpGet("{id:guid}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> GetById(Guid id)
    {
        var t = await _tenantService.GetTenantByIdAsync(id);
        return t is null ? NotFound() : Ok(t);
    }

    // ─── Current user's tenant ───────────────────────────────────
    [HttpGet("mine")]
    [Authorize(Roles = "Admin,Client")]
    public async Task<IActionResult> GetMine()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Unauthorized();

        var t = await _tenantService.GetTenantByUserIdAsync(userId);
        return t is null ? NotFound() : Ok(t);
    }

    // ─── Admin: create an empty tenant ───────────────────────────
    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Create([FromBody] CreateTenantDTO dto)
    {
        var t = await _tenantService.CreateTenantAsync(dto);
        return CreatedAtAction(nameof(GetById), new { id = t.Id }, t);
    }

    // ─── Admin: assign / unassign a user ─────────────────────────
    [HttpPut("{id:guid}/users/{userId}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> AssignUser(Guid id, string userId)
    {
        var ok = await _tenantService.AssignUserToTenantAsync(id, userId);
        return ok ? NoContent() : BadRequest(new { message = "Tenant or user not found." });
    }

    [HttpDelete("{id:guid}/users/{userId}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> RemoveUser(Guid id, string userId)
    {
        var ok = await _tenantService.RemoveUserFromTenantAsync(id, userId);
        return ok ? NoContent() : BadRequest(new { message = "User not in this tenant." });
    }

    // ─── Self-service: owners create their own tenant (staff cannot) ─────
    [HttpPost("self")]
    [Authorize(Roles = "Admin,Client")]
    public async Task<IActionResult> CreateSelf([FromBody] AddTenantDTO dto)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Unauthorized();

        var t = await _tenantService.AddTenantForUserAsync(userId, dto);
        return t is null
            ? BadRequest(new { message = "User not found or already assigned to a tenant." })
            : Ok(t);
    }

    // ─── Admin: update / delete ──────────────────────────────────
    [HttpPut("{id:guid}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateTenantDTO dto)
    {
        var t = await _tenantService.UpdateTenantAsync(id, dto);
        return t is null ? NotFound() : Ok(t);
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(Guid id)
    {
        var ok = await _tenantService.DeleteTenantAsync(id);
        return ok
            ? NoContent()
            : BadRequest(new { message = "Tenant not found or still has users/stores." });
    }
}