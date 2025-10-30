using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TaskManagementApi.Shared.DTOs;
using TaskManagementApi.Shared.Utilities;

namespace TaskManagementApi.Shared.Middleware;

public class GlobalExceptionHandlerMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<GlobalExceptionHandlerMiddleware> _logger;

    public GlobalExceptionHandlerMiddleware(RequestDelegate next, ILogger<GlobalExceptionHandlerMiddleware> logger)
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
            await HandleExceptionAsync(context, ex);
        }
    }

    private async Task HandleExceptionAsync(HttpContext context, Exception exception)
    {
        // Sanitize potentially user-controlled values before logging
        var traceId = context.TraceIdentifier ?? string.Empty;
        var method = InputSanitization.SanitizeForLogging(context.Request?.Method);
        var path = InputSanitization.SanitizeForLogging(context.Request?.Path.Value);
        var exMessage = InputSanitization.SanitizeForLogging(exception.Message);

        _logger.LogError(exception, "Unhandled exception reached global handler (TraceId: {TraceId}) for request {Method} {Path} - {Message}", traceId, method, path, exMessage);

        // Map common exception types to appropriate HTTP status codes
        var statusCode = exception switch
        {
            ArgumentNullException => StatusCodes.Status400BadRequest,
            ArgumentException => StatusCodes.Status400BadRequest,
            ValidationException => StatusCodes.Status400BadRequest,
            KeyNotFoundException => StatusCodes.Status404NotFound,
            UnauthorizedAccessException => StatusCodes.Status401Unauthorized,
            DbUpdateConcurrencyException => StatusCodes.Status409Conflict,
            DbUpdateException => StatusCodes.Status500InternalServerError,
            NotImplementedException => StatusCodes.Status501NotImplemented,
            _ => StatusCodes.Status500InternalServerError
        };

        // Build a structured error response
        var error = new ErrorResponse
        {
            Message = statusCode == StatusCodes.Status500InternalServerError
                ? "An unexpected error occurred."
                : exception.Message,
            TraceId = traceId
        };

        // Include validation details when available
        if (exception is ValidationException vex && vex.ValidationResult != null)
        {
            var validationErrors = new Dictionary<string, string[]>();
            var memberNames = vex.ValidationResult.MemberNames?.ToList() ?? new List<string> { string.Empty };
            foreach (var member in memberNames)
            {
                var key = string.IsNullOrWhiteSpace(member) ? "" : member;
                validationErrors[key] = new[] { vex.ValidationResult.ErrorMessage ?? vex.Message };
            }

            error.ValidationErrors = validationErrors;
            error.Details = vex.Message;
        }

        // In development include stack trace details to aid debugging
        var env = context.RequestServices.GetService<IHostEnvironment>();
        if (env != null && env.IsDevelopment())
        {
            // include full exception details only in development
            error.Details = exception.ToString();
        }

        context.Response.StatusCode = statusCode;
        context.Response.ContentType = "application/json";

        var options = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
        var payload = JsonSerializer.Serialize(error, options);

        await context.Response.WriteAsync(payload);
    }
}
