using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;

namespace FastBip.Errors;

/// <summary>
/// The single place that turns failures into HTTP responses.
/// <para>
/// Every response body is RFC 7807 ProblemDetails (application/problem+json).
/// A <c>message</c> extension repeats <c>detail</c> so clients written against
/// the old <c>{ message }</c> shape keep working without a coordinated release.
/// </para>
/// <para>
/// Unexpected exceptions are logged with the request path and answered with a
/// generic 500: internal messages must not leak to a customer.
/// </para>
/// </summary>
public sealed class ApiExceptionMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ApiExceptionMiddleware> _logger;

    public ApiExceptionMiddleware(RequestDelegate next, ILogger<ApiExceptionMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (ApiException exception)
        {
            // Expected domain failure: 4xx, no stack trace, no error log noise.
            await WriteProblemAsync(context, exception.StatusCode, exception.Message);
        }
        catch (KeyNotFoundException exception)
        {
            // Safety net for older service code and LINQ Single() on a missing
            // row. The internal message stays in the log, not in the answer.
            _logger.LogWarning(
                exception,
                "Missing resource for {Method} {Path}.",
                context.Request.Method,
                context.Request.Path);

            await WriteProblemAsync(
                context,
                StatusCodes.Status404NotFound,
                "The requested resource was not found.");
        }
        catch (ArgumentException exception)
        {
            // Framework argument errors can carry internal details; answer with
            // a fixed message and keep the detail in the log.
            _logger.LogWarning(
                exception,
                "Invalid argument for {Method} {Path}.",
                context.Request.Method,
                context.Request.Path);

            await WriteProblemAsync(
                context,
                StatusCodes.Status400BadRequest,
                "The request is not valid.");
        }
        catch (Exception exception)
        {
            _logger.LogError(
                exception,
                "Unhandled exception for {Method} {Path}.",
                context.Request.Method,
                context.Request.Path);

            await WriteProblemAsync(
                context,
                StatusCodes.Status500InternalServerError,
                "An unexpected error occurred. Try again or contact support.");
        }
    }

    private static async Task WriteProblemAsync(HttpContext context, int statusCode, string message)
    {
        // The response is already on the wire; nothing can be added to it.
        if (context.Response.HasStarted)
            return;

        var problem = new ProblemDetails
        {
            Status = statusCode,
            Title = ReasonPhrases.GetReasonPhrase(statusCode),
            Detail = message,
            Instance = context.Request.Path
        };

        // Backward compatibility: the SPA and the tests read `message`.
        problem.Extensions["message"] = message;
        problem.Extensions["traceId"] = Activity.Current?.Id ?? context.TraceIdentifier;

        context.Response.Clear();
        context.Response.StatusCode = statusCode;
        context.Response.ContentType = "application/problem+json";

        await context.Response.WriteAsJsonAsync(
            problem,
            options: null,
            contentType: "application/problem+json");
    }
}
