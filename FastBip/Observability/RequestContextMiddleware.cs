using System.Security.Claims;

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

    public RequestContextMiddleware(RequestDelegate next, ILogger<RequestContextMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);

        using (_logger.BeginScope(new Dictionary<string, object?>
        {
            ["userId"] = string.IsNullOrEmpty(userId) ? "anonymous" : userId,
            ["method"] = context.Request.Method,
            ["path"] = context.Request.Path.Value
        }))
        {
            await _next(context);

            // Logged once per request, after the status is known.
            _logger.LogInformation(
                "{Method} {Path} answered {StatusCode}.",
                context.Request.Method,
                context.Request.Path.Value,
                context.Response.StatusCode);
        }
    }
}
