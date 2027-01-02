using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FastBip.Controllers;

/// <summary>
/// Public runtime configuration for QR codes and customer links. The frontend
/// never hardcodes a domain: every printed QR is built from this base URL.
/// </summary>
[ApiController]
[Route("api/public/config")]
public class PublicConfigController : ControllerBase
{
    private readonly IConfiguration _configuration;

    public PublicConfigController(IConfiguration configuration)
    {
        _configuration = configuration;
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult GetConfig()
    {
        var baseUrl = _configuration["Frontend:BaseUrl"]?.Trim().TrimEnd('/');

        if (string.IsNullOrWhiteSpace(baseUrl)
            || !Uri.TryCreate(baseUrl, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
        {
            return Ok(new { baseUrl = string.Empty });
        }

        return Ok(new { baseUrl = $"{uri.Scheme}://{uri.Authority}" });
    }
}
