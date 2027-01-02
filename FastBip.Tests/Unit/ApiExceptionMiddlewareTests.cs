using System.Text;
using FastBip.Errors;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace FastBip.Tests.Unit;

/// <summary>
/// Unexpected internal exceptions must not echo their message to the client
/// (Phase 2 finding F-14). Expected ApiException messages still pass through.
/// </summary>
public sealed class ApiExceptionMiddlewareTests
{
    [Fact]
    public async Task InternalArgumentException_ReturnsGeneric400()
    {
        var middleware = new ApiExceptionMiddleware(
            _ => throw new ArgumentException("secret internal parameter", "hiddenParam"),
            NullLogger<ApiExceptionMiddleware>.Instance);

        var context = CreateContext();
        await middleware.InvokeAsync(context);

        var body = await ReadBodyAsync(context);

        Assert.Equal(StatusCodes.Status400BadRequest, context.Response.StatusCode);
        Assert.Contains("The request is not valid.", body);
        Assert.DoesNotContain("secret internal", body);
        Assert.DoesNotContain("hiddenParam", body);
    }

    [Fact]
    public async Task InternalKeyNotFound_ReturnsGeneric404()
    {
        var middleware = new ApiExceptionMiddleware(
            _ => throw new KeyNotFoundException("Sequence contains no elements (Users)"),
            NullLogger<ApiExceptionMiddleware>.Instance);

        var context = CreateContext();
        await middleware.InvokeAsync(context);

        var body = await ReadBodyAsync(context);

        Assert.Equal(StatusCodes.Status404NotFound, context.Response.StatusCode);
        Assert.Contains("The requested resource was not found.", body);
        Assert.DoesNotContain("Sequence", body);
        Assert.DoesNotContain("Users", body);
    }

    [Fact]
    public async Task ExpectedApiException_KeepsItsMessage()
    {
        var middleware = new ApiExceptionMiddleware(
            _ => throw new BadRequestException("Order number must be between 101 and 130."),
            NullLogger<ApiExceptionMiddleware>.Instance);

        var context = CreateContext();
        await middleware.InvokeAsync(context);

        var body = await ReadBodyAsync(context);

        Assert.Equal(StatusCodes.Status400BadRequest, context.Response.StatusCode);
        Assert.Contains("Order number must be between 101 and 130.", body);
    }

    private static DefaultHttpContext CreateContext()
    {
        var context = new DefaultHttpContext();
        context.Request.Path = "/api/test";
        context.Response.Body = new MemoryStream();
        return context;
    }

    private static async Task<string> ReadBodyAsync(HttpContext context)
    {
        context.Response.Body.Position = 0;
        using var reader = new StreamReader(context.Response.Body, Encoding.UTF8);
        return await reader.ReadToEndAsync();
    }
}
