using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Northgate.Api.Errors;
using Northgate.Api.Middleware;

namespace Northgate.Tests;

public class ExceptionMiddlewareTests
{
    [Fact]
    public async Task Unexpected_exception_returns_generic_error_without_leaking_details()
    {
        using var loggerFactory = LoggerFactory.Create(builder => builder.SetMinimumLevel(LogLevel.None));
        var middleware = new ExceptionMiddleware(
            _ => Task.FromException(new InvalidOperationException("private connection detail")),
            loggerFactory.CreateLogger<ExceptionMiddleware>());
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();

        await middleware.InvokeAsync(context);

        Assert.Equal(StatusCodes.Status500InternalServerError, context.Response.StatusCode);
        Assert.Equal("application/json", context.Response.ContentType);

        context.Response.Body.Position = 0;
        var json = await new StreamReader(context.Response.Body).ReadToEndAsync();
        var error = JsonSerializer.Deserialize<ApiErrorResponse>(
            json, new JsonSerializerOptions(JsonSerializerDefaults.Web));

        Assert.NotNull(error);
        Assert.Equal("INTERNAL_ERROR", error.Code);
        Assert.Equal("An unexpected error occurred.", error.Message);
        Assert.Empty(error.Details);
        Assert.DoesNotContain("private connection detail", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("InvalidOperationException", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("StackTrace", json, StringComparison.OrdinalIgnoreCase);
    }
}