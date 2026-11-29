namespace SpocOrbit.Platform.WebApi.Middlewares;

/// <summary>Adds a baseline set of security response headers to every response.</summary>
public sealed class SecurityHeadersMiddleware : IMiddleware
{
    public async Task InvokeAsync(HttpContext context, RequestDelegate next)
    {
        var headers = context.Response.Headers;
        headers["X-Content-Type-Options"] = "nosniff";
        headers["X-Frame-Options"] = "DENY";
        headers["Referrer-Policy"] = "no-referrer";
        headers["X-XSS-Protection"] = "0";
        await next(context).ConfigureAwait(false);
    }
}
