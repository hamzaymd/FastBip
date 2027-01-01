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

    // ─── Current user's branding (any member: staff, owner or admin) ──
    [HttpGet("mine/branding")]
    [Authorize]
    public async Task<IActionResult> GetMyBranding()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Unauthorized();

        var branding = await _tenantService.GetBrandingForUserAsync(userId);
        return branding is null ? NotFound() : Ok(branding);
    }

    // ─── Owner: upload / remove the logo of the own workspace ────
    [HttpPost("mine/logo")]
    [Authorize(Roles = "Admin,Client")]
    public async Task<IActionResult> UploadMyLogo([FromBody] TenantLogoDTO dto)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Unauthorized();

        var branding = await _tenantService.GetBrandingForUserAsync(userId);
        if (branding is null) return NotFound(new { message = "You do not belong to a tenant yet." });

        var t = await _tenantService.SetLogoAsync(branding.TenantId, dto.ImageBase64);
        return t is null ? NotFound() : Ok(t);
    }

    [HttpDelete("mine/logo")]
    [Authorize(Roles = "Admin,Client")]
    public async Task<IActionResult> RemoveMyLogo()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Unauthorized();

        var branding = await _tenantService.GetBrandingForUserAsync(userId);
        if (branding is null) return NotFound(new { message = "You do not belong to a tenant yet." });

        var t = await _tenantService.RemoveLogoAsync(branding.TenantId);
        return t is null ? NotFound() : Ok(t);
    }

    // ─── Owner: website and Instagram links of the own workspace ──
    [HttpPut("mine/links")]
    [Authorize(Roles = "Admin,Client")]
    public async Task<IActionResult> UpdateMyLinks([FromBody] TenantSocialLinksDTO dto)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Unauthorized();

        var branding = await _tenantService.GetBrandingForUserAsync(userId);
        if (branding is null) return NotFound(new { message = "You do not belong to a tenant yet." });

        var t = await _tenantService.SetSocialLinksAsync(branding.TenantId, dto);
        return t is null ? NotFound() : Ok(t);
    }

    // ─── Admin: website and Instagram links for any tenant ───────
    [HttpPut("{id:guid}/links")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> UpdateLinks(Guid id, [FromBody] TenantSocialLinksDTO dto)
    {
        var t = await _tenantService.SetSocialLinksAsync(id, dto);
        return t is null ? NotFound() : Ok(t);
    }

    // ─── Admin: upload / remove a logo for any tenant ────────────
    [HttpPost("{id:guid}/logo")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> UploadLogo(Guid id, [FromBody] TenantLogoDTO dto)
    {
        var t = await _tenantService.SetLogoAsync(id, dto.ImageBase64);
        return t is null ? NotFound() : Ok(t);
    }

    [HttpDelete("{id:guid}/logo")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> RemoveLogo(Guid id)
    {
        var t = await _tenantService.RemoveLogoAsync(id);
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

    // ─── Admin: stores of one tenant (to assign staff to a store) ──
    [HttpGet("{id:guid}/stores")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> GetStores(Guid id)
    {
        var stores = await _tenantService.GetStoresAsync(id);
        return stores is null ? NotFound() : Ok(stores);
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