using System.Security.Claims;
using FastBip.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FastBip.Controllers;

[ApiController]
[Route("api/dashboard")]
[Authorize(Roles = "Admin,Client")]
public class DashboardController : ControllerBase
{
    private readonly IDashboardService _dashboardService;

    public DashboardController(IDashboardService dashboardService)
    {
        _dashboardService = dashboardService;
    }

    // GET: api/dashboard/summary
    [HttpGet("summary")]
    public async Task<IActionResult> GetSummary()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (string.IsNullOrEmpty(userId))
            return Unauthorized();

        var summary = await _dashboardService.GetSummaryAsync(userId, User.IsInRole("Admin"));

        return Ok(summary);
    }
}
