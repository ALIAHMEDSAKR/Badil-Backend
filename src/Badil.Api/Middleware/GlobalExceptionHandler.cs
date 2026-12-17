using Badil.Api.Models;
using Badil.Application.Common.Exceptions;
using Microsoft.AspNetCore.Diagnostics;

namespace Badil.Api.Middleware;

public sealed class GlobalExceptionHandler : IExceptionHandler
{
    private const string ValidationErrorCode = "VALIDATION_ERROR";
    private const string InternalServerErrorCode = "INTERNAL_SERVER_ERROR";

    private readonly ILogger<GlobalExceptionHandler> _logger;

    public GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(httpContext);
        ArgumentNullException.ThrowIfNull(exception);

        ErrorResponse response;

        if (exception is RequestValidationException validationException)
        {
            httpContext.Response.StatusCode = StatusCodes.Status400BadRequest;

            response = new ErrorResponse(
                Code: ValidationErrorCode,
                Message: "One or more validation errors occurred.",
                ValidationErrors: validationException.Errors);
        }
        else
        {
            httpContext.Response.StatusCode = StatusCodes.Status500InternalServerError;

            // Keep exception details in internal logs only. The response contains no
            // stack trace, exception type, file path, or internal message.
            _logger.LogError(exception, "Unhandled API exception");

            response = new ErrorResponse(
                Code: InternalServerErrorCode,
                Message: "An unexpected error occurred.",
                ValidationErrors: new Dictionary<string, string[]>());
        }

        await httpContext.Response.WriteAsJsonAsync(response, cancellationToken);
        return true;
    }
}
