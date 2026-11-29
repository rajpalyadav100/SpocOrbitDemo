using System.Security.Claims;
using System.Threading.RateLimiting;
using SpocOrbit.Platform.Application.Configuration;
using Microsoft.AspNetCore.RateLimiting;

namespace SpocOrbit.Platform.WebApi.Extensions;

/// <summary>DG-LAUNCH-001: rate limiting. Uses ASP.NET Core's built-in limiter (no new dependency).
/// Partitioned by authenticated user id when available, otherwise by remote IP — so throttling an
/// abusive tenant doesn't collaterally throttle every other tenant sharing a NAT'd corporate IP, and
/// unauthenticated abuse (e.g. login attempts) is still bounded per-source.</summary>
public static partial class BuilderExtensions
{
    public static IServiceCollection AddRateLimitingConfiguration(this IServiceCollection services, IConfiguration configuration)
    {
        var options = configuration.GetSection(RateLimitingOptions.SectionName).Get<RateLimitingOptions>() ?? new RateLimitingOptions();
        services.AddSingleton(options);

        services.AddRateLimiter(rl =>
        {
            rl.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            rl.OnRejected = async (context, ct) =>
            {
                context.HttpContext.Response.Headers.RetryAfter = "60";
                context.HttpContext.Response.ContentType = "application/json";
                await context.HttpContext.Response.WriteAsync(
                    """{"success":false,"message":"Too many requests. Please slow down and try again shortly."}""", ct);
            };

            // Applies to every request unless a more specific policy is attached to the endpoint.
            rl.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(httpContext =>
            {
                if (!options.Enabled) return RateLimitPartition.GetNoLimiter("disabled");

                // BE-BILL-002: signed provider webhooks arrive in bursts from a few IPs; a separate, larger per-IP budget
                // keeps them from being answered 429 by the general limit (the signature is still checked on every call).
                if (httpContext.Request.Path.Value?.Contains("/billing/webhooks/", StringComparison.OrdinalIgnoreCase) == true)
                {
                    return RateLimitPartition.GetFixedWindowLimiter($"webhook:{httpContext.Connection.RemoteIpAddress}", _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 600,
                        Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0
                    });
                }

                var key = PartitionKey(httpContext);
                return RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = options.GlobalPermitLimit,
                    Window = TimeSpan.FromSeconds(options.GlobalWindowSeconds),
                    QueueLimit = options.QueueLimit
                });
            });

            // Opt-in via [EnableRateLimiting("expensive")] on controllers/actions that do real
            // external work per request (AI calls, live page re-fetches) — see FixesController,
            // VerificationController, and SeoController.GenerateCopySuggestion.
            rl.AddPolicy("expensive", httpContext =>
            {
                if (!options.Enabled) return RateLimitPartition.GetNoLimiter("disabled");
                var key = PartitionKey(httpContext);
                return RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = options.ExpensivePermitLimit,
                    Window = TimeSpan.FromSeconds(options.ExpensiveWindowSeconds),
                    QueueLimit = options.QueueLimit
                });
            });

            // BE-FIX-001: client-reported "code copied" events are audited, so they get their own per-user limit
            // (60 per minute) to keep a misbehaving client from flooding the audit table.
            rl.AddPolicy("fix-copy", httpContext =>
            {
                if (!options.Enabled) return RateLimitPartition.GetNoLimiter("disabled");
                return RateLimitPartition.GetFixedWindowLimiter(PartitionKey(httpContext), _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = 60,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0
                });
            });

            // BE-FIX-002: verification requests start a page fetch or browser run, so each user gets 10 per minute.
            rl.AddPolicy("verification-request", httpContext =>
            {
                if (!options.Enabled) return RateLimitPartition.GetNoLimiter("disabled");
                return RateLimitPartition.GetFixedWindowLimiter(PartitionKey(httpContext), _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = 10,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0
                });
            });

            // UTH-001: forgot / validate / reset password are anonymous and send email or probe tokens, so each source IP shares
            // one small budget (10 per 15 minutes covers a full request -> validate -> reset flow with retries).
            rl.AddPolicy("password-reset", httpContext =>
            {
                if (!options.Enabled) return RateLimitPartition.GetNoLimiter("disabled");
                return RateLimitPartition.GetFixedWindowLimiter($"ip:{httpContext.Connection.RemoteIpAddress}", _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = 10,
                    Window = TimeSpan.FromMinutes(15),
                    QueueLimit = 0
                });
            });

            // AUTH-002: verify-email and resend-verification are anonymous and probe tokens or send email, so each source IP shares one
            // small budget. Per-account cooldown/rolling limits are enforced (silently) in AuthService so they hold across instances.
            rl.AddPolicy("email-verification", httpContext =>
            {
                if (!options.Enabled) return RateLimitPartition.GetNoLimiter("disabled");
                return RateLimitPartition.GetFixedWindowLimiter($"ip:{httpContext.Connection.RemoteIpAddress}", _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = 10,
                    Window = TimeSpan.FromMinutes(15),
                    QueueLimit = 0
                });
            });

            // UTH-001: change password verifies the current password, so each signed-in user gets 10 attempts per 15 minutes.
            rl.AddPolicy("password-change", httpContext =>
            {
                if (!options.Enabled) return RateLimitPartition.GetNoLimiter("disabled");
                return RateLimitPartition.GetFixedWindowLimiter(PartitionKey(httpContext), _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = 10,
                    Window = TimeSpan.FromMinutes(15),
                    QueueLimit = 0
                });
            });
        });

        return services;
    }

    public static IApplicationBuilder UseRateLimitingMiddleware(this IApplicationBuilder app) => app.UseRateLimiter();

    private static string PartitionKey(HttpContext ctx) =>
        ctx.User.Identity?.IsAuthenticated == true
            ? $"user:{ctx.User.FindFirst(ClaimTypes.NameIdentifier)?.Value}"
            : $"ip:{ctx.Connection.RemoteIpAddress}";
}
