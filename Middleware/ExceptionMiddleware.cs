using System.Net;
using System.Text.Json;

namespace AuthService.Middleware;

public class ExceptionMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionMiddleware> _logger;

    public ExceptionMiddleware(RequestDelegate next, ILogger<ExceptionMiddleware> logger)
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
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unhandled exception: {Message}", ex.Message);
            await HandleExceptionAsync(context, ex);
        }
    }

    private static Task HandleExceptionAsync(HttpContext context, Exception ex)
    {
        var statusCode = ex.Message switch
        {
            "Email already in use."        => HttpStatusCode.Conflict,
            "Username already taken."      => HttpStatusCode.Conflict,
            "Invalid credentials."         => HttpStatusCode.Unauthorized,
            "Invalid refresh token."       => HttpStatusCode.Unauthorized,
            "Refresh token has been revoked." => HttpStatusCode.Unauthorized,
            "Refresh token has expired."   => HttpStatusCode.Unauthorized,
            _                              => HttpStatusCode.InternalServerError
        };

        var response = new
        {
            statusCode = (int)statusCode,
            message = ex.Message
        };

        context.Response.ContentType = "application/json";
        context.Response.StatusCode = (int)statusCode;

        return context.Response.WriteAsync(JsonSerializer.Serialize(response));
    }
}