using System.Net;
using System.Text.RegularExpressions;

namespace SpocOrbit.Platform.Application.Crawling;

/// <summary>
/// DG-ON-002: name-based host rules shared by configuration validation and the infrastructure SSRF guard (pure).
/// IP-literal checks stay in the infrastructure <c>SsrfGuard</c>; this class rejects internal hostnames up front.
/// </summary>
public static class HostPolicy
{
    private static readonly string[] ForbiddenSuffixes =
        { ".localhost", ".local", ".internal", ".localdomain", ".lan", ".home", ".corp", ".intranet", ".private" };

    private static readonly HashSet<string> ForbiddenNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "localhost", "metadata", "metadata.google.internal", "instance-data", "kubernetes", "kubernetes.default"
    };

    private static readonly Regex DomainName = new(
        @"^(?=.{1,253}$)([a-z0-9]([a-z0-9-]{0,61}[a-z0-9])?\.)+[a-z]{2,63}$",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase, TimeSpan.FromMilliseconds(100));

    /// <summary>True for an IPv4/IPv6 literal host (with or without brackets).</summary>
    public static bool IsIpLiteral(string? host) =>
        !string.IsNullOrWhiteSpace(host) && IPAddress.TryParse(host.Trim().Trim('[', ']'), out _);

    /// <summary>
    /// True when a hostname must never be crawled: loopback/metadata names, internal suffixes and single-label (intranet) names.
    /// IP literals return false here; they are judged by the IP rules.
    /// </summary>
    public static bool IsForbiddenHostName(string? host)
    {
        if (string.IsNullOrWhiteSpace(host))
        {
            return true;
        }
        var h = host.Trim().TrimEnd('.').ToLowerInvariant();
        if (IsIpLiteral(h))
        {
            return false;
        }
        return ForbiddenNames.Contains(h)
               || !h.Contains('.')
               || ForbiddenSuffixes.Any(h.EndsWith);
    }

    /// <summary>True for a syntactically valid public-style domain name (no IP literals, no internal names).</summary>
    public static bool IsValidDomain(string? domain) =>
        !string.IsNullOrWhiteSpace(domain) && DomainName.IsMatch(domain.Trim()) && !IsForbiddenHostName(domain);

    /// <summary>True when <paramref name="candidate"/> is the site itself (or a sub-domain when allowed) or is covered by an allowed domain.</summary>
    public static bool IsInScope(Uri site, Uri candidate, bool allowSubdomains, IReadOnlyList<string>? allowedDomains)
    {
        if (UrlNormalizer.IsSameSite(site, candidate, allowSubdomains))
        {
            return true;
        }

        var host = candidate.Host.ToLowerInvariant();
        return allowedDomains is not null && allowedDomains.Any(d =>
        {
            var domain = d.Trim().TrimEnd('.').ToLowerInvariant();
            return host == domain || host.EndsWith("." + domain, StringComparison.Ordinal);
        });
    }
}
