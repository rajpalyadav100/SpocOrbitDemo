namespace SpocOrbit.Platform.Application.Crawling;

/// <summary>
/// DG-OFF-002: reads the Crawl-delay directive of robots.txt. <see cref="RobotsPolicy"/> (shared with the On-Page crawler) deliberately ignores it, so
/// this separate pure helper keeps On-Page behaviour unchanged. The most specific user-agent group wins, with "*" as the fallback.
/// </summary>
public static class RobotsCrawlDelay
{
    /// <summary>Seconds requested for <paramref name="userAgent"/>, or null when none is declared.</summary>
    public static double? Parse(string? text, string userAgent)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;

        var ua = (userAgent ?? string.Empty).Trim().ToLowerInvariant();
        var groups = new List<(List<string> Agents, double? Delay)>();
        List<string>? agents = null;
        var collecting = false;

        foreach (var raw in text.Split('\n'))
        {
            var line = raw;
            var hash = line.IndexOf('#');
            if (hash >= 0) line = line[..hash];
            var colon = line.IndexOf(':');
            if (colon <= 0) continue;

            var field = line[..colon].Trim().ToLowerInvariant();
            var value = line[(colon + 1)..].Trim();

            if (field == "user-agent")
            {
                if (!collecting || agents is null)
                {
                    agents = new List<string>();
                    groups.Add((agents, null));
                }
                agents.Add(value.ToLowerInvariant());
                collecting = true;
            }
            else
            {
                collecting = false;
                if (field == "crawl-delay" && groups.Count > 0 && double.TryParse(value, System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture, out var delay) && delay >= 0)
                {
                    groups[^1] = (groups[^1].Agents, delay);
                }
            }
        }

        var specific = groups
            .Where(g => g.Delay is not null && g.Agents.Any(a => a != "*" && a.Length > 0 && ua.Contains(a)))
            .OrderByDescending(g => g.Agents.Where(a => a != "*" && ua.Contains(a)).Max(a => a.Length))
            .Select(g => g.Delay)
            .FirstOrDefault();
        return specific ?? groups.Where(g => g.Delay is not null && g.Agents.Contains("*")).Select(g => g.Delay).FirstOrDefault();
    }
}
