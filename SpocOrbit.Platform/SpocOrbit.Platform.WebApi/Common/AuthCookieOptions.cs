namespace SpocOrbit.Platform.WebApi.Common;

/// <summary>Cookie + redirect settings for the auth flow, bound from the "Auth" section.</summary>
public sealed class AuthCookieOptions
{
    public const string SectionName = "Auth";

    // BE-REN-001: renamed from dg_*; the old names are still read/cleared via LegacyBrand.
    public string AccessCookieName { get; set; } = "so_access";
    public string RefreshCookieName { get; set; } = "so_refresh";
    public string OAuthStateCookieName { get; set; } = "so_oauth_state";

    /// <summary>Secure flag on cookies. Keep true in production (HTTPS).</summary>
    public bool CookieSecure { get; set; } = true;

    /// <summary>Optional cookie domain (e.g. ".spocdev.com"). Null = host-only.</summary>
    public string? CookieDomain { get; set; }

    /// <summary>Where the SPA lives; OAuth callbacks redirect here.</summary>
    public string FrontendUrl { get; set; } = "http://localhost:5173";

    /// <summary>Public base URL of this API; used to build OAuth redirect URIs.</summary>
    public string ApiBaseUrl { get; set; } = "https://localhost:7080";

    public int AccessTokenMinutes { get; set; } = 15;
    public int RefreshTokenDays { get; set; } = 14;
}
