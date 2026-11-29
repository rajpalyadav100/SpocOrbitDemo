using SpocOrbit.Platform.Application.Models.Auth;
using SpocOrbit.Platform.Infrastructure.Compatibility;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace SpocOrbit.Platform.WebApi.Common;

/// <summary>Writes/reads/clears the HttpOnly auth cookies. Centralises all cookie policy.</summary>
public sealed class AuthCookieWriter
{
    private readonly AuthCookieOptions _options;

    public AuthCookieWriter(IOptions<AuthCookieOptions> options) => _options = options.Value;

    public AuthCookieOptions Options => _options;

    public void WriteTokens(HttpResponse response, TokenPair tokens)
    {
        response.Cookies.Append(_options.AccessCookieName, tokens.AccessToken, Build(response, tokens.AccessExpiresAt, "/"));
        // Refresh cookie is scoped to the auth endpoints so it isn't sent on every request.
        response.Cookies.Append(_options.RefreshCookieName, tokens.RefreshToken, Build(response, tokens.RefreshExpiresAt, "/api/v1/auth"));
        // BE-REN-001: re-issued under the new names, so expire any pre-rename cookies.
        ExpireLegacy(response, includeOAuthState: false);
    }

    public string? ReadRefresh(HttpRequest request) =>
        ReadWithLegacy(request, _options.RefreshCookieName, LegacyBrand.OldRefreshCookieName);

    public string? ReadAccess(HttpRequest request) =>
        ReadWithLegacy(request, _options.AccessCookieName, LegacyBrand.OldAccessCookieName);

    public void Clear(HttpResponse response)
    {
        response.Cookies.Delete(_options.AccessCookieName, Build(response, DateTimeOffset.UnixEpoch, "/"));
        response.Cookies.Delete(_options.RefreshCookieName, Build(response, DateTimeOffset.UnixEpoch, "/api/v1/auth"));
        ExpireLegacy(response, includeOAuthState: false);
    }

    public void WriteOAuthState(HttpResponse response, string state) =>
        response.Cookies.Append(_options.OAuthStateCookieName, state,
            Build(response, DateTimeOffset.UtcNow.AddMinutes(10), "/api/v1/auth"));

    public string? ReadOAuthState(HttpRequest request) =>
        ReadWithLegacy(request, _options.OAuthStateCookieName, LegacyBrand.OldOAuthStateCookieName);

    public void ClearOAuthState(HttpResponse response)
    {
        response.Cookies.Delete(_options.OAuthStateCookieName, Build(response, DateTimeOffset.UnixEpoch, "/api/v1/auth"));
        ExpireLegacy(response, includeOAuthState: true);
    }

    /// <summary>BE-REN-001 shim: new name first, then the pre-rename name.</summary>
    private static string? ReadWithLegacy(HttpRequest request, string name, string legacyName) =>
        request.Cookies.TryGetValue(name, out var v) ? v
        : request.Cookies.TryGetValue(legacyName, out var old) ? old
        : null;

    /// <summary>BE-REN-001 shim: expires pre-rename cookies (same paths as when they were set). Skipped for
    /// any name an operator still configures explicitly, so we never delete the live cookie.</summary>
    private void ExpireLegacy(HttpResponse response, bool includeOAuthState)
    {
        if (_options.AccessCookieName != LegacyBrand.OldAccessCookieName)
            response.Cookies.Delete(LegacyBrand.OldAccessCookieName, Build(response, DateTimeOffset.UnixEpoch, "/"));
        if (_options.RefreshCookieName != LegacyBrand.OldRefreshCookieName)
            response.Cookies.Delete(LegacyBrand.OldRefreshCookieName, Build(response, DateTimeOffset.UnixEpoch, "/api/v1/auth"));
        if (includeOAuthState && _options.OAuthStateCookieName != LegacyBrand.OldOAuthStateCookieName)
            response.Cookies.Delete(LegacyBrand.OldOAuthStateCookieName, Build(response, DateTimeOffset.UnixEpoch, "/api/v1/auth"));
    }

    private CookieOptions Build(HttpResponse response, DateTimeOffset expires, string path) => new()
    {
        HttpOnly = true,
        // Only mark Secure when the request is actually HTTPS. This prevents the browser from
        // silently dropping the cookie in HTTP dev runs (e.g. Docker on :8080) where the base
        // config sets CookieSecure=true — which otherwise causes a "No refresh token" on refresh.
        Secure = _options.CookieSecure && response.HttpContext.Request.IsHttps,
        // Lax (not Strict) so the cookies are reliably sent on same-site XHR and top-level
        // navigations/redirects (incl. the OAuth return); Strict drops them in several flows.
        SameSite = SameSiteMode.Lax,
        Expires = expires,
        Path = path,
        Domain = string.IsNullOrWhiteSpace(_options.CookieDomain) ? null : _options.CookieDomain,
        IsEssential = true
    };
}
