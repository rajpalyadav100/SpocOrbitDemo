namespace SpocOrbit.Platform.Application.Seo.Cannibalization;

/// <summary>BE-ON-010: page URL normalization and validation for keyword mappings. Pure.</summary>
public static class KeywordUrl
{
    /// <summary>
    /// Resolves <paramref name="pageUrl"/> (absolute, or a path starting with "/") against the website and returns the stored form (scheme and host
    /// lower-cased, fragment dropped, trailing slash removed except for the root). Null when it is not an http(s) URL of the website's host
    /// (a leading "www." is ignored when comparing hosts).
    /// </summary>
    public static string? Normalize(string? pageUrl, string websiteUrl)
    {
        if (string.IsNullOrWhiteSpace(pageUrl)) return null;
        if (!Uri.TryCreate(websiteUrl, UriKind.Absolute, out var site)) return null;

        var candidate = pageUrl.Trim();
        if (candidate.StartsWith('/')) candidate = $"{site.Scheme}://{site.Authority}{candidate}";
        if (!Uri.TryCreate(candidate, UriKind.Absolute, out var uri)) return null;
        if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) return null;
        if (!string.Equals(StripWww(uri.Host), StripWww(site.Host), StringComparison.OrdinalIgnoreCase)) return null;

        // The root has no trailing slash ("https://example.com"), so a stored URL always equals its comparison key once lower-cased.
        var path = uri.AbsolutePath.TrimEnd('/');
        return $"{uri.Scheme}://{uri.Authority.ToLowerInvariant()}{path}{uri.Query}";
    }

    /// <summary>Comparison key of a URL: lower-case, no fragment, no trailing slash except the root. Tolerant of unparsable input.</summary>
    public static string Key(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return string.Empty;
        var trimmed = url.Trim();
        var hash = trimmed.IndexOf('#');
        if (hash >= 0) trimmed = trimmed[..hash];
        return trimmed.ToLowerInvariant().TrimEnd('/');
    }

    private static string StripWww(string host) => host.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? host[4..] : host;
}
