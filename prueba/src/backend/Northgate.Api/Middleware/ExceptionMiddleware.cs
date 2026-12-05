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
            context.Response.ContentType = "application/json";
            context.Response.StatusCode = ex.StatusCode;
            var body = new ApiErrorResponse(ex.Code, ex.Message, ex.Details);
            await context.Response.WriteAsync(JsonSerializer.Serialize(body, JsonOptions));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unhandled error");
            context.Response.ContentType = "application/json";
            context.Response.StatusCode = StatusCodes.Status500InternalServerError;
            var body = new ApiErrorResponse("INTERNAL_ERROR", "An unexpected error occurred.", []);
            await context.Response.WriteAsync(JsonSerializer.Serialize(body, JsonOptions));
        }
    }
}
