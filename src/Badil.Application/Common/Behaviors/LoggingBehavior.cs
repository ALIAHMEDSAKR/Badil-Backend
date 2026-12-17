using System.Diagnostics;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Badil.Application.Common.Behaviors;

public sealed class LoggingBehavior<TRequest, TResponse>
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    private readonly ILogger<LoggingBehavior<TRequest, TResponse>> _logger;

    public LoggingBehavior(ILogger<LoggingBehavior<TRequest, TResponse>> logger)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(next);

        var requestName = typeof(TRequest).Name;
        var stopwatch = Stopwatch.StartNew();

        // CorrelationId is supplied by the API's Serilog LogContext middleware.
        // Application deliberately does not depend on HttpContext or Serilog directly.
        _logger.LogInformation(
            "Handling MediatR request {RequestName}",
            requestName);

        try
        {
            var response = await next();
            stopwatch.Stop();

            _logger.LogInformation(
                "Handled MediatR request {RequestName} in {DurationMs} ms",
                requestName,
                stopwatch.Elapsed.TotalMilliseconds);

            return response;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            stopwatch.Stop();

            _logger.LogInformation(
                "MediatR request {RequestName} was cancelled after {DurationMs} ms",
                requestName,
                stopwatch.Elapsed.TotalMilliseconds);

            throw;
        }
        catch (Exception exception)
        {
            stopwatch.Stop();

            _logger.LogError(
                exception,
                "MediatR request {RequestName} failed after {DurationMs} ms",
                requestName,
                stopwatch.Elapsed.TotalMilliseconds);

            throw;
        }
    }
}
