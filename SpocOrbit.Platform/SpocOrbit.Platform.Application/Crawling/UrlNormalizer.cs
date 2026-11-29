namespace SpocOrbit.Platform.Application.Crawling;

/// <summary>Canonicalises URLs and decides same-site membership (pure; unit-testable).</summary>
public static class UrlNormalizer
{
    /// <summary>
    /// Resolves <paramref name="raw"/> against <paramref name="baseUri"/> and returns a canonical
    /// absolute http(s) URL (lowercased scheme/host, no fragment, no trailing slash on root),
    /// or null when it is not a usable http(s) URL.
    /// </summary>
    public static string? Normalize(string? raw, Uri? baseUri = null)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        var value = raw.Trim();

        Uri? uri;
        if (baseUri is not null)
        {
            if (!Uri.TryCreate(baseUri, value, out uri))
            {
                return null;
            }
        }
        else if (!Uri.TryCreate(value, UriKind.Absolute, out uri))
        {
            return null;
        }

        if (uri is null || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            return null;
        }

        var builder = new UriBuilder(uri)
        {
            Host = uri.Host.ToLowerInvariant(),
            Scheme = uri.Scheme.ToLowerInvariant(),
            Fragment = string.Empty
        };

        // Drop default ports so :443/:80 don't create duplicates.
        if ((builder.Scheme == Uri.UriSchemeHttps && builder.Port == 443) ||
            (builder.Scheme == Uri.UriSchemeHttp && builder.Port == 80))
        {
            builder.Port = -1;
        }

        var normalized = builder.Uri.GetComponents(
            UriComponents.SchemeAndServer | UriComponents.PathAndQuery, UriFormat.UriEscaped);

        // Trim a trailing slash from the path only (never from the query), except for the bare root.
        // DG-CRAWL-XXX: previously the whole string was trimmed, so a query value ending in '/' was altered.
        var q = normalized.IndexOf('?');
        var path = q < 0 ? normalized : normalized[..q];
        var query = q < 0 ? string.Empty : normalized[q..];
        if (path.EndsWith('/'))
        {
            var trimmed = path.TrimEnd('/');
            path = trimmed.Length > builder.Uri.GetLeftPart(UriPartial.Authority).Length ? trimmed : trimmed + "/";
        }
        return path + query;
    }

    /// <summary>
    /// DG-CRAWL-XXX: the single identity of a page within one crawl job, built from a <see cref="NormalizeForCrawl"/> result.
    /// The scheme is ignored (http and https of the same URL are one page) and a leading "www." is folded onto the website's
    /// own host (www and apex are one page). Path case and the sorted, non-tracking query are kept, so genuinely distinct
    /// pages stay distinct. Returns null when <paramref name="normalizedUrl"/> is not an absolute URL.
    /// </summary>
    public static string? IdentityKey(string? normalizedUrl, Uri root)
    {
        if (string.IsNullOrWhiteSpace(normalizedUrl) || !Uri.TryCreate(normalizedUrl, UriKind.Absolute, out var uri))
        {
            return null;
        }

        var host = uri.Host.ToLowerInvariant();
        var siteHost = StripWww(root.Host.ToLowerInvariant());
        if (string.Equals(StripWww(host), siteHost, StringComparison.Ordinal))
        {
            host = siteHost;
        }

        var authority = uri.IsDefaultPort ? host : host + ":" + uri.Port.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var path = uri.GetComponents(UriComponents.Path | UriComponents.KeepDelimiter, UriFormat.UriEscaped);
        if (path.Length == 0)
        {
            path = "/";
        }
        var query = uri.GetComponents(UriComponents.Query | UriComponents.KeepDelimiter, UriFormat.UriEscaped);
        return authority + path + query;
    }

    /// <summary>DG-CRAWL-XXX: SHA-256 of an <see cref="IdentityKey"/>; persisted as crawl_pages.url_key (unique per job).</summary>
    public static byte[] UrlKey(string identityKey) =>
        System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(identityKey));

    private static string StripWww(string host) =>
        host.StartsWith("www.", StringComparison.Ordinal) ? host[4..] : host;

    private static readonly string[] TrackingParams = { "gclid", "fbclid", "msclkid", "mc_cid", "mc_eid", "yclid", "dclid" };

    /// <summary>
    /// DG-ON-002 crawl-queue policy on top of <see cref="Normalize"/>: rejects URLs carrying credentials, drops tracking
    /// query parameters (utm_*, gclid, fbclid, ...) and sorts the remaining parameters so equivalent URLs dedupe.
    /// Returns null when the URL is not a usable http(s) URL.
    /// </summary>
    public static string? NormalizeForCrawl(string? raw, Uri? baseUri = null)
    {
        // Credentials are stripped by Normalize, so they must be detected on the resolved URL before normalising.
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }
        var probe = baseUri is not null
            ? (Uri.TryCreate(baseUri, raw.Trim(), out var resolved) ? resolved : null)
            : (Uri.TryCreate(raw.Trim(), UriKind.Absolute, out var absolute) ? absolute : null);
        if (probe is null || !string.IsNullOrEmpty(probe.UserInfo))
        {
            return null;
        }

        var normalized = Normalize(raw, baseUri);
        if (normalized is null)
        {
            return null;
        }

        var q = normalized.IndexOf('?');
        if (q < 0)
        {
            return normalized;
        }

        var kept = normalized[(q + 1)..]
            .Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Where(p =>
            {
                var key = p.Split('=', 2)[0];
                return !key.StartsWith("utm_", StringComparison.OrdinalIgnoreCase)
                       && !TrackingParams.Contains(key, StringComparer.OrdinalIgnoreCase);
            })
            .OrderBy(p => p, StringComparer.Ordinal)
            .ToList();

        var path = normalized[..q];
        return kept.Count == 0 ? path : path + "?" + string.Join('&', kept);
    }

    /// <summary>True when <paramref name="candidate"/> is on the same site as <paramref name="site"/>.</summary>
    public static bool IsSameSite(Uri site, Uri candidate, bool allowSubdomains)
    {
        var a = site.Host.ToLowerInvariant();
        var b = candidate.Host.ToLowerInvariant();
        if (string.Equals(a, b, StringComparison.Ordinal))
        {
            return true;
        }
        return allowSubdomains && b.EndsWith("." + a, StringComparison.Ordinal);
    }
}
