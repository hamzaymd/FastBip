using System.Security.Claims;
using System.Text.RegularExpressions;

namespace FastBip.Observability;

/// <summary>
/// Adds the caller and the outcome to every log line written during a request.
/// Support questions ("why did this owner get a 400?") are answered by grepping
/// one user id, not by correlating timestamps across requests.
/// <para>
/// Must run after <c>UseAuthentication</c>, which is what populates
/// <c>HttpContext.User</c>.
/// </para>
/// </summary>
public sealed class RequestContextMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<RequestContextMiddleware> _logger;

    // Customer order tokens travel in the path; never write them to the logs.
    private static readonly Regex PublicOrderPath = new(
        @"^(/api/public/orders/)([^/]+)(/.*)?$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>Masks the order token in a public order path before logging.</summary>
    internal static string SafePath(string? path)
    {
        if (string.IsNullOrEmpty(path))
            return string.Empty;

        var match = PublicOrderPath.Match(path);

        if (!match.Success)
            return path;

        var suffix = match.Groups[3].Success ? match.Groups[3].Value : string.Empty;

        return $"{match.Groups[1].Value}***{suffix}";
    }

    public RequestContextMiddleware(RequestDelegate next, ILogger<RequestContextMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        var path = SafePath(context.Request.Path.Value);

        using (_logger.BeginScope(new Dictionary<string, object?>
        {
            ["userId"] = string.IsNullOrEmpty(userId) ? "anonymous" : userId,
            ["method"] = context.Request.Method,
            ["path"] = path
        }))
        {
            await _next(context);

            // Logged once per request, after the status is known.
            _logger.LogInformation(
                "{Method} {Path} answered {StatusCode}.",
                context.Request.Method,
                path,
                context.Response.StatusCode);
        }
    }
}
