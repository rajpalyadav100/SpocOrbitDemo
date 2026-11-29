namespace SpocOrbit.Platform.Infrastructure.Compatibility;

/// <summary>
/// BE-REN-001: the ONLY place the pre-rename (Dev Growth) strings may live. They are kept for one
/// release so sessions, tokens and customer firewall allow-lists keep working; DG-REN-002 removes
/// this file together with every usage. The CI brand guard allow-lists this path.
/// </summary>
public static class LegacyBrand
{
    /// <summary>Old crawler token customers allow-listed in WAFs/firewalls and robots.txt.</summary>
    public const string OldUserAgentToken = "DevGrowthBot";

    /// <summary>Old JWT issuer; still accepted on validation, never issued.</summary>
    public const string OldIssuer = "devgrowth.spocdev";

    /// <summary>Old JWT audience; still accepted on validation, never issued.</summary>
    public const string OldAudience = "devgrowth.clients";

    public const string OldAccessCookieName = "dg_access";
    public const string OldRefreshCookieName = "dg_refresh";
    public const string OldOAuthStateCookieName = "dg_oauth_state";

    /// <summary>Outbound crawler user agent. Carries both tokens so old allow-list rules still match.
    /// The bot-info URL is a placeholder until the product owner supplies the real one.</summary>
    public const string CrawlerUserAgent =
        "Mozilla/5.0 (compatible; SpocOrbitBot/1.0; formerly " + OldUserAgentToken + "; +https://spocorbit.example/bot)";
}
