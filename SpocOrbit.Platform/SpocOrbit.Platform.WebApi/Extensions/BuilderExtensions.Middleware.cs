using SpocOrbit.Platform.WebApi.Middlewares;
using HealthChecks.UI.Client;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.DependencyInjection;

namespace SpocOrbit.Platform.WebApi.Extensions;

/// <summary>Middleware registration + HTTP-pipeline wiring for the WebApi.</summary>
public static partial class BuilderExtensions
{
    public static IServiceCollection AddApiMiddlewares(this IServiceCollection services)
    {
        services.AddTransient<ExceptionMiddleware>();
        services.AddTransient<CorrelationIdMiddleware>();
        services.AddTransient<SecurityHeadersMiddleware>();
        return services;
    }

    public static IApplicationBuilder UseExceptionMiddleware(this IApplicationBuilder app)
        => app.UseMiddleware<ExceptionMiddleware>();

    public static IApplicationBuilder UseCorrelationIdMiddleware(this IApplicationBuilder app)
        => app.UseMiddleware<CorrelationIdMiddleware>();

    public static IApplicationBuilder UseSecurityHeadersMiddleware(this IApplicationBuilder app)
        => app.UseMiddleware<SecurityHeadersMiddleware>();

    public static WebApplication MapHealthEndpoints(this WebApplication app)
    {
        // DG-LAUNCH-001: explicitly anonymous. These are hit by container orchestrators/load
        // balancers with no auth token — the new global FallbackPolicy (RequireAuthenticatedUser)
        // would otherwise 401 every liveness/readiness probe and make the service look unhealthy.
        app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false })
            .AllowAnonymous();
        app.MapHealthChecks("/health/ready", new HealthCheckOptions
        {
            Predicate = check => check.Tags.Contains("ready"),
            ResponseWriter = UIResponseWriter.WriteHealthCheckUIResponse
        }).AllowAnonymous();
        return app;
    }
}
