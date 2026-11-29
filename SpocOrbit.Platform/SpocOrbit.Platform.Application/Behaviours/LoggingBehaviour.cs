using System.Diagnostics;
using SpocOrbit.Platform.Domain.Exceptions;
using MediatR;
using Microsoft.Extensions.Logging;

namespace SpocOrbit.Platform.Application.Behaviours;

/// <summary>Structured start/stop/timing logs around every MediatR request.</summary>
public sealed class LoggingBehaviour<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    private readonly ILogger<LoggingBehaviour<TRequest, TResponse>> _logger;

    public LoggingBehaviour(ILogger<LoggingBehaviour<TRequest, TResponse>> logger) => _logger = logger;

    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        var name = typeof(TRequest).Name;
        var sw = Stopwatch.StartNew();
        _logger.LogInformation("Handling {RequestName}", name);
        try
        {
            var response = await next().ConfigureAwait(false);
            sw.Stop();
            _logger.LogInformation("Handled {RequestName} in {ElapsedMs}ms", name, sw.ElapsedMilliseconds);
            return response;
        }
        catch (BillingException ex)
        {
            // BUG-BILL-001: a coded billing outcome (not purchasable, not an upgrade, ...) is expected business flow, not an error.
            sw.Stop();
            _logger.LogWarning("{RequestName} rejected after {ElapsedMs}ms: {BillingCode}", name, sw.ElapsedMilliseconds, ex.Code);
            throw;
        }
        catch (Exception ex)
        {
            sw.Stop();
            _logger.LogError(ex, "{RequestName} failed after {ElapsedMs}ms", name, sw.ElapsedMilliseconds);
            throw;
        }
    }
}
