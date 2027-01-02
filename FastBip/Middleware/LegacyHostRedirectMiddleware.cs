namespace FastBip.Middleware;

/// <summary>
/// Sends visitors and old printed QR codes from a legacy host to the current
/// public domain, keeping the path and query string (and therefore order
/// tokens) unchanged. Only hosts listed in Frontend:LegacyHosts are redirected.
/// </summary>
public sealed class LegacyHostRedirectMiddleware
{
    private readonly RequestDelegate _next;
    private readonly HashSet<string> _legacyHosts;
    private readonly string? _canonicalBaseUrl;

    public LegacyHostRedirectMiddleware(
        RequestDelegate next,
        IConfiguration configuration)
    {
        _next = next;

        _legacyHosts = (configuration.GetSection("Frontend:LegacyHosts").Get<string[]>() ?? [])
            .Select(host => host.Trim().ToLowerInvariant())
            .Where(host => host.Length > 0)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var baseUrl = configuration["Frontend:BaseUrl"]?.Trim().TrimEnd('/');

        _canonicalBaseUrl =
            Uri.TryCreate(baseUrl, UriKind.Absolute, out var uri)
                && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
                ? $"{uri.Scheme}://{uri.Authority}"
                : null;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        if (_legacyHosts.Count == 0 || _canonicalBaseUrl is null)
        {
            await _next(context);
            return;
        }

        if (!HttpMethods.IsGet(context.Request.Method)
            && !HttpMethods.IsHead(context.Request.Method))
        {
            await _next(context);
            return;
        }

        // Host header may include a port (old.domain:443 or old.domain:8080).
        var host = context.Request.Host.Host.Trim().ToLowerInvariant();

        if (!_legacyHosts.Contains(host))
        {
            await _next(context);
            return;
        }

        var target = _canonicalBaseUrl
            + context.Request.PathBase
            + context.Request.Path
            + context.Request.QueryString;

        context.Response.StatusCode = StatusCodes.Status301MovedPermanently;
        context.Response.Headers.Location = target;
        context.Response.Headers.CacheControl = "public, max-age=3600";
    }
}
