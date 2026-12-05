namespace Northgate.Api.Errors;

public class ApiException : Exception
{
    public string Code { get; }
    public int StatusCode { get; }
    public IReadOnlyList<ApiErrorDetail> Details { get; }

    public ApiException(string code, string message, int statusCode = 409, IEnumerable<ApiErrorDetail>? details = null)
        : base(message)
    {
        Code = code;
        StatusCode = statusCode;
        Details = details?.ToList() ?? [];
    }

    public static ApiException Validation(string message, params ApiErrorDetail[] details) =>
        new("VALIDATION_ERROR", message, 400, details);

    public static ApiException NotFound(string message) =>
        new("NOT_FOUND", message, 404);

    public static ApiException Conflict(string code, string message) =>
        new(code, message, 409);
}

public record ApiErrorDetail(string? Field, string Message);

public record ApiErrorResponse(string Code, string Message, IReadOnlyList<ApiErrorDetail> Details);
