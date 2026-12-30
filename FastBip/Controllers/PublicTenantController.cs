using FastBip.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FastBip.Controllers;

/// <summary>
/// Public workspace branding: logo image and web app manifest. Browsers fetch
/// these without an account when a customer or owner adds the site to the
/// Home Screen.
/// </summary>
[ApiController]
[Route("api/public/tenants")]
public class PublicTenantController : ControllerBase
{
    private readonly ITenantService _tenantService;

    public PublicTenantController(ITenantService tenantService) =>
        _tenantService = tenantService;

    [HttpGet("{tenantId:guid}/logo")]
    [AllowAnonymous]
    public async Task<IActionResult> GetLogo(Guid tenantId)
    {
        var logo = await _tenantService.GetLogoAsync(tenantId);

        if (logo is null)
            return NotFound();

        Response.Headers.CacheControl = "public, max-age=86400";

        return File(logo, "image/png");
    }

    [HttpGet("{tenantId:guid}/manifest.webmanifest")]
    [AllowAnonymous]
    public async Task<IActionResult> GetManifest(Guid tenantId)
    {
        var branding = await _tenantService.GetBrandingAsync(tenantId);

        if (branding is null)
            return NotFound();

        // Customer order pages pass their own path as start_url so the installed
        // icon opens that order page, not the staff login. Only order paths are
        // accepted; anything else falls back to the staff start page.
        var requestedStart = Request.Query["start"].ToString();
        var orderStart = requestedStart.StartsWith("/order/", StringComparison.Ordinal)
            && !requestedStart.StartsWith("//", StringComparison.Ordinal)
            && !requestedStart.Contains("..", StringComparison.Ordinal);

        var startUrl = orderStart ? requestedStart : "/";

        var icons = string.IsNullOrEmpty(branding.LogoUrl)
            ? new object[]
            {
                new
                {
                    src = "/icons/icon-192.png",
                    sizes = "192x192",
                    type = "image/png",
                    purpose = "any"
                },
                new
                {
                    src = "/icons/icon-512.png",
                    sizes = "512x512",
                    type = "image/png",
                    purpose = "any"
                },
                new
                {
                    src = "/icons/icon-maskable-512.png",
                    sizes = "512x512",
                    type = "image/png",
                    purpose = "maskable"
                }
            }
            : new object[]
            {
                new
                {
                    src = branding.LogoUrl,
                    // The browser resizes every upload to 512×512. Give the real
                    // size: some browsers ignore raster icons marked "any".
                    sizes = "512x512",
                    type = "image/png",
                    purpose = "any"
                },
                new
                {
                    src = branding.LogoUrl,
                    sizes = "512x512",
                    type = "image/png",
                    purpose = "maskable"
                }
            };

        var manifest = new
        {
            name = branding.TenantName,
            short_name = branding.TenantName,
            description = "Take orders, show QR tracking links and follow them from the counter.",
            id = startUrl,
            start_url = startUrl,
            scope = orderStart ? "/order/" : "/",
            display = "standalone",
            orientation = "portrait-primary",
            background_color = "#f4ecdf",
            theme_color = "#7a1f2b",
            lang = "en",
            categories = new[] { "business", "food", "productivity" },
            icons
        };

        return new JsonResult(manifest) { ContentType = "application/manifest+json" };
    }
}
