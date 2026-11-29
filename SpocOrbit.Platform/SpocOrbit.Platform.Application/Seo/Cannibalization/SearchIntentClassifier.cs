using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Application.Seo.Cannibalization;

/// <summary>
/// BE-ON-010.4: deterministic, rule-based search-intent labelling from the keyword, URL, title, H1 and page type. It is a heuristic, not a search-engine
/// classification: it returns null when the cues are absent or tie, so intent is only reported where classification is available. Pure.
/// </summary>
public static class SearchIntentClassifier
{
    private static readonly string[] Transactional =
        { "buy", "price", "pricing", "cost", "order", "purchase", "cart", "checkout", "subscribe", "signup", "sign-up", "trial", "discount", "coupon", "quote", "demo" };

    private static readonly string[] Commercial =
        { "best", "top", "review", "reviews", "compare", "comparison", "vs", "alternative", "alternatives", "software", "tool", "tools", "service", "services",
          "agency", "company", "case-studies", "case-study", "features", "solutions" };

    private static readonly string[] Informational =
        { "how", "what", "why", "when", "guide", "guides", "tutorial", "tips", "learn", "checklist", "blog", "article", "articles", "examples", "ideas", "meaning" };

    private static readonly string[] Navigational =
        { "login", "log-in", "signin", "sign-in", "contact", "about", "careers", "support", "dashboard", "home", "homepage", "portal" };

    /// <summary>The intent whose cues score highest, or null when nothing matches or the top score is shared. The keyword counts double (it is what the user searches).</summary>
    public static SearchIntent? Classify(string keyword, string? url, string? title, string? h1, string? pageType)
    {
        var scores = new Dictionary<SearchIntent, int>
        {
            [SearchIntent.Transactional] = 0, [SearchIntent.Commercial] = 0, [SearchIntent.Informational] = 0, [SearchIntent.Navigational] = 0
        };

        Score(scores, Words(keyword), 2);
        Score(scores, Words(url), 1);
        Score(scores, Words(title), 1);
        Score(scores, Words(h1), 1);

        switch (pageType)
        {
            case "Article": scores[SearchIntent.Informational]++; break;
            case "Product": scores[SearchIntent.Commercial]++; break;
            case "Service": scores[SearchIntent.Commercial]++; break;
        }

        var ordered = scores.OrderByDescending(s => s.Value).ThenBy(s => (int)s.Key).ToList();
        if (ordered[0].Value == 0) return null;
        if (ordered.Count > 1 && ordered[1].Value == ordered[0].Value) return null;
        return ordered[0].Key;
    }

    private static void Score(Dictionary<SearchIntent, int> scores, HashSet<string> words, int weight)
    {
        if (words.Count == 0) return;
        scores[SearchIntent.Transactional] += weight * Transactional.Count(words.Contains);
        scores[SearchIntent.Commercial] += weight * Commercial.Count(words.Contains);
        scores[SearchIntent.Informational] += weight * Informational.Count(words.Contains);
        scores[SearchIntent.Navigational] += weight * Navigational.Count(words.Contains);
    }

    private static HashSet<string> Words(string? text)
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(text)) return set;
        // Keep hyphenated cues ("case-studies") and also their parts ("case", "studies").
        foreach (var raw in text.Split(new[] { ' ', '/', '_', '.', ',', ':', ';', '?', '&', '=', '|', '(', ')', '"', '\'' }, StringSplitOptions.RemoveEmptyEntries))
        {
            set.Add(raw);
            if (raw.Contains('-')) foreach (var part in raw.Split('-', StringSplitOptions.RemoveEmptyEntries)) set.Add(part);
        }
        return set;
    }
}
