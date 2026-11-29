using System.Text.RegularExpressions;

namespace SpocOrbit.Platform.Application.Crawling;

/// <summary>
/// DG-ON-002: parsed robots.txt for one host and one user agent (pure; unit-testable). The most specific user-agent group wins
/// (falling back to "*"), the longest matching rule wins, and Allow beats Disallow on a tie. Supports "*" and "$" wildcards.
/// </summary>
public sealed class RobotsPolicy
{
    private sealed record Rule(bool Allow, string Pattern, Regex Matcher);

    private readonly IReadOnlyList<Rule> _rules;
    private readonly bool _disallowAll;

    private RobotsPolicy(IReadOnlyList<Rule> rules, IReadOnlyList<string> sitemaps, bool disallowAll)
    {
        _rules = rules;
        Sitemaps = sitemaps;
        _disallowAll = disallowAll;
    }

    /// <summary>Everything is allowed (no robots.txt, or a 4xx response).</summary>
    public static RobotsPolicy AllowAll { get; } = new(Array.Empty<Rule>(), Array.Empty<string>(), false);

    /// <summary>Sitemap URLs declared in robots.txt.</summary>
    public IReadOnlyList<string> Sitemaps { get; }

    /// <summary>
    /// Policy for a robots.txt fetch outcome: 2xx is parsed, 5xx means "temporarily unavailable" and disallows everything
    /// (RFC 9309), anything else (404, network error) allows everything.
    /// </summary>
    public static RobotsPolicy FromFetch(int? statusCode, string? text, string userAgent)
    {
        if (statusCode is >= 200 and < 300 && text is not null)
        {
            return Parse(text, userAgent);
        }
        return statusCode is >= 500 ? new RobotsPolicy(Array.Empty<Rule>(), Array.Empty<string>(), true) : AllowAll;
    }

    public static RobotsPolicy Parse(string? text, string userAgent)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return AllowAll;
        }

        var ua = (userAgent ?? string.Empty).Trim().ToLowerInvariant();
        var groups = new List<(List<string> Agents, List<Rule> Rules)>();
        var sitemaps = new List<string>();
        var current = default((List<string> Agents, List<Rule> Rules));
        var collectingAgents = false;

        foreach (var rawLine in text.Split('\n'))
        {
            var line = rawLine;
            var hash = line.IndexOf('#');
            if (hash >= 0)
            {
                line = line[..hash];
            }
            var colon = line.IndexOf(':');
            if (colon <= 0)
            {
                continue;
            }

            var field = line[..colon].Trim().ToLowerInvariant();
            var value = line[(colon + 1)..].Trim();

            switch (field)
            {
                case "user-agent":
                    if (!collectingAgents || current.Agents is null)
                    {
                        current = (new List<string>(), new List<Rule>());
                        groups.Add(current);
                    }
                    current.Agents.Add(value.ToLowerInvariant());
                    collectingAgents = true;
                    break;
                case "allow":
                case "disallow":
                    collectingAgents = false;
                    if (current.Rules is not null && value.Length > 0)
                    {
                        current.Rules.Add(new Rule(field == "allow", value, ToRegex(value)));
                    }
                    break;
                case "sitemap":
                    if (value.Length > 0)
                    {
                        sitemaps.Add(value);
                    }
                    break;
                default:
                    collectingAgents = false;
                    break;
            }
        }

        // Most specific agent token wins; "*" is the fallback.
        var chosen = groups
            .Where(g => g.Agents.Any(a => a != "*" && a.Length > 0 && ua.Contains(a)))
            .OrderByDescending(g => g.Agents.Where(a => a != "*" && ua.Contains(a)).Max(a => a.Length))
            .Select(g => g.Rules)
            .FirstOrDefault()
            ?? groups.Where(g => g.Agents.Contains("*")).Select(g => g.Rules).FirstOrDefault()
            ?? new List<Rule>();

        return new RobotsPolicy(chosen, sitemaps, false);
    }

    /// <summary>True when <paramref name="pathAndQuery"/> (e.g. "/a/b?x=1") may be fetched.</summary>
    public bool IsAllowed(string pathAndQuery)
    {
        if (_disallowAll)
        {
            return false;
        }

        var path = string.IsNullOrEmpty(pathAndQuery) ? "/" : pathAndQuery;
        Rule? best = null;
        foreach (var rule in _rules)
        {
            if (!rule.Matcher.IsMatch(path))
            {
                continue;
            }
            if (best is null || rule.Pattern.Length > best.Pattern.Length
                || (rule.Pattern.Length == best.Pattern.Length && rule.Allow && !best.Allow))
            {
                best = rule;
            }
        }
        return best?.Allow ?? true;
    }

    private static Regex ToRegex(string pattern)
    {
        var anchored = pattern.EndsWith('$');
        var body = anchored ? pattern[..^1] : pattern;
        var expr = "^" + Regex.Escape(body).Replace("\\*", ".*") + (anchored ? "$" : string.Empty);
        return new Regex(expr, RegexOptions.CultureInvariant | RegexOptions.Singleline, TimeSpan.FromMilliseconds(100));
    }
}
