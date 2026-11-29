using System.Text.Json;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Domain.Exceptions;
using Microsoft.Extensions.Logging;

namespace SpocOrbit.Platform.WebApi.Middlewares;

/// <summary>
/// Converts domain/validation exceptions into the uniform <see cref="ApiResponse{T}"/> envelope
/// with the correct HTTP status code, and logs unexpected errors.
/// </summary>
public sealed class ExceptionMiddleware : IMiddleware
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly ILogger<ExceptionMiddleware> _logger;

    public ExceptionMiddleware(ILogger<ExceptionMiddleware> logger) => _logger = logger;

    public async Task InvokeAsync(HttpContext context, RequestDelegate next)
    {
        try
        {
            await next(context).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            await HandleAsync(context, ex).ConfigureAwait(false);
        }
    }

    private async Task HandleAsync(HttpContext context, Exception exception)
    {
        var (statusCode, message, errors) = exception switch
        {
            EntitlementException e => (StatusCodes.Status402PaymentRequired, e.Message,
                                       (IReadOnlyDictionary<string, string[]>?)new Dictionary<string, string[]>
                                       {
                                           ["upgradeRequired"] = new[] { "true" },
                                           ["feature"] = new[] { e.FeatureCode },
                                           ["limit"] = new[] { e.Limit?.ToString() ?? "" },
                                           ["used"] = new[] { e.Used.ToString() }
                                       }),
            BillingException bl => (bl.StatusCode, bl.Message,
                                       (IReadOnlyDictionary<string, string[]>?)new Dictionary<string, string[]>(bl.Extra ?? new Dictionary<string, string[]>())
                                       {
                                           ["code"] = new[] { bl.Code },
                                           ["traceId"] = new[] { context.TraceIdentifier }
                                       }),
            ValidationException v => (StatusCodes.Status422UnprocessableEntity, v.Message, v.Errors),
            NotFoundException n   => (StatusCodes.Status404NotFound, n.Message, null),
            UnauthorizedException u => (StatusCodes.Status401Unauthorized, u.Message, null),
            ForbiddenException f  => (StatusCodes.Status403Forbidden, f.Message, null),
            // AUTH-002: machine-readable so the web app can show the "Verify your email to continue" modal.
            EmailVerificationRequiredException ev => (StatusCodes.Status403Forbidden, ev.Message,
                                       (IReadOnlyDictionary<string, string[]>?)new Dictionary<string, string[]>
                                       {
                                           ["code"] = new[] { EmailVerificationRequiredException.ErrorCode }
                                       }),
            ConflictException c   => (StatusCodes.Status409Conflict, c.Message, null),
            ExternalServiceException x => (StatusCodes.Status502BadGateway, x.Message, null),
            ServiceBusyException b => (StatusCodes.Status503ServiceUnavailable, b.Message, null),
            PreconditionFailedException p => (StatusCodes.Status412PreconditionFailed, p.Message, null),
            PreconditionRequiredException r => (StatusCodes.Status428PreconditionRequired, r.Message,
                                       (IReadOnlyDictionary<string, string[]>?)new Dictionary<string, string[]>
                                       {
                                           ["code"] = new[] { "PRECONDITION_REQUIRED" }
                                       }),
            VerificationRequiredException vr => (StatusCodes.Status409Conflict, vr.Message,
                                       (IReadOnlyDictionary<string, string[]>?)new Dictionary<string, string[]>
                                       {
                                           ["code"] = new[] { VerificationRequiredException.ErrorCode },
                                           ["verifyUrl"] = new[] { vr.VerifyUrl }
                                       }),
            RateLimitedException rle => (StatusCodes.Status429TooManyRequests, rle.Message,
                                       (IReadOnlyDictionary<string, string[]>?)new Dictionary<string, string[]>
                                       {
                                           ["code"] = new[] { RateLimitedException.ErrorCode },
                                           ["retryAfterSeconds"] = new[] { rle.RetryAfterSeconds.ToString() }
                                       }),
            _                     => (StatusCodes.Status500InternalServerError,
                                      "An unexpected error occurred.", (IReadOnlyDictionary<string, string[]>?)null)
        };

        if (statusCode == StatusCodes.Status500InternalServerError)
        {
            _logger.LogError(exception, "Unhandled exception");
        }
        else if (exception is EntitlementException entitlement)
        {
            // Entitlement failures are business events worth monitoring/alerting on in the cloud.
            _logger.LogWarning("Entitlement blocked: feature={Feature} used={Used} limit={Limit}",
                entitlement.FeatureCode, entitlement.Used, entitlement.Limit);
        }

        if (exception is RateLimitedException limited)
            context.Response.Headers.RetryAfter = limited.RetryAfterSeconds.ToString();

        context.Response.ContentType = "application/json";
        context.Response.StatusCode = statusCode;
        var body = ApiResponse<object>.Fail(message, errors);
        await context.Response.WriteAsync(JsonSerializer.Serialize(body, JsonOptions)).ConfigureAwait(false);
    }
}
