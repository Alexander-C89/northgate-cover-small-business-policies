using System.Text.Json;
using Northgate.Api.Errors;

namespace Northgate.Api.Middleware;

public class ExceptionMiddleware(RequestDelegate next, ILogger<ExceptionMiddleware> logger)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (ApiException ex)
        {
            logger.LogInformation(ex, "Business/API error {Code}", ex.Code);
            await WriteErrorAsync(context, ex.StatusCode, ApiErrorResponse.FromException(ex));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unhandled error");
            await WriteErrorAsync(context, StatusCodes.Status500InternalServerError, ApiErrorResponse.Unexpected());
        }
    }

    private static async Task WriteErrorAsync(HttpContext context, int statusCode, ApiErrorResponse response)
    {
        context.Response.ContentType = "application/json";
        context.Response.StatusCode = statusCode;
        await context.Response.WriteAsync(JsonSerializer.Serialize(response, JsonOptions));
    }
}
