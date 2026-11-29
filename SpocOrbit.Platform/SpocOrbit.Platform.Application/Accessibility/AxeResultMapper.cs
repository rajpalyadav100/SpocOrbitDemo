using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Models.Accessibility;
using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Application.Accessibility;

/// <summary>Output of <see cref="AxeResultMapper.Map"/>: findings to store plus counters for monitoring.</summary>
public sealed record AxeMapResult(
    IReadOnlyList<A11yFindingDraft> Drafts,
    IReadOnlyDictionary<string, int> Dropped,
    IReadOnlyList<string> UnmappedRuleIds);

/// <summary>
/// BE-A11Y-001. Pure (no I/O, no clock): turns raw axe output — which is untrusted, because the customer's
/// page runs in the same JavaScript context as axe — into sanitized findings. Rule title/description/help URL
/// always come from the rule catalogue, never from the page or from axe's own text.
/// </summary>
public static class AxeResultMapper
{
    public const string UnmappedRuleCode = "A11Y_UNMAPPED";
    public const int MaxEvidenceBytes = 32 * 1024;
    private const int MaxTargetEntries = 5;
    private const int MaxTargetChars = 300;
    private const int MaxFailureSummaryChars = 1000;
    private const int MaxElementCount = 10_000;

    private static readonly Regex ValidRuleId = new("^[a-z0-9-]{1,80}$", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly JsonSerializerOptions EvidenceJson = new(JsonSerializerDefaults.Web);

    public static AxeMapResult Map(AxeRunResult result, Guid websiteId, string normalizedUrl, string axeVersion,
        AccessibilityRuleSet rules, AccessibilityOptions options)
    {
        var dropped = new Dictionary<string, int>();
        var unmapped = new List<string>();
        var groups = new Dictionary<(string Code, string ReviewType), Group>();

        void Consume(IEnumerable<AxeRule> axeRules, bool incomplete)
        {
            foreach (var rule in axeRules)
            {
                if (string.IsNullOrEmpty(rule.Id) || !ValidRuleId.IsMatch(rule.Id))
                {
                    Drop(dropped, "invalid_rule_id");
                    continue;
                }

                var info = rules.FindByAxeRuleId(rule.Id);
                if (info is { IsEnabled: false })
                {
                    Drop(dropped, "rule_disabled");
                    continue;
                }

                var isUnmapped = info is null && rules.Count > 0;
                if (isUnmapped) unmapped.Add(rule.Id);

                var code = info?.PlatformRuleCode
                    ?? (isUnmapped ? UnmappedRuleCode : AxeRuleMap.ToPlatformRuleCode(rule.Id));
                var needsReview = incomplete || isUnmapped || info is { AlwaysManualReview: true };
                var reviewType = needsReview ? A11yReviewType.NeedsReview : A11yReviewType.Automated;

                if (!groups.TryGetValue((code, reviewType), out var group))
                {
                    group = new Group(rule.Id, code, reviewType, incomplete, info);
                    groups[(code, reviewType)] = group;
                }

                group.Impact = Max(group.Impact, HighestImpact(rule));
                group.TotalNodes = Math.Min(MaxElementCount, group.TotalNodes + rule.Nodes.Count);
                foreach (var node in rule.Nodes)
                {
                    if (group.Elements.Count >= options.MaxNodesPerRule) break;
                    group.Elements.Add(SanitizeNode(node, options.MaxEvidenceChars));
                }
            }
        }

        Consume(result.Violations, incomplete: false);
        if (options.IncludeIncomplete) Consume(result.Incomplete, incomplete: true);

        var drafts = groups.Values
            .OrderBy(g => g.Code, StringComparer.Ordinal)
            .ThenBy(g => g.ReviewType, StringComparer.Ordinal)
            .Select(g => ToDraft(g, websiteId, normalizedUrl, axeVersion))
            .ToList();

        return new AxeMapResult(drafts, dropped, unmapped);
    }

    /// <summary>
    /// SHA-256 hex of <c>a11y|v1|{websiteId}|{normalizedUrl}|{ruleCode}|{reviewType}</c>. Selectors are left out
    /// on purpose (they change too often), so the same issue on the same page keeps its fingerprint across crawls.
    /// </summary>
    public static string Fingerprint(Guid websiteId, string normalizedUrl, string ruleCode, string reviewType)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes($"a11y|v1|{websiteId}|{normalizedUrl}|{ruleCode}|{reviewType}"));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    private static A11yFindingDraft ToDraft(Group g, Guid websiteId, string url, string axeVersion)
    {
        var info = g.Info;
        var severity = info?.DefaultSeverity ?? AxeRuleMap.SeverityFor(g.Impact);
        var elements = g.Elements;
        var truncated = g.TotalNodes > elements.Count;

        var json = SerializeEvidence(g, axeVersion, elements, truncated, out var keptElements);
        var first = keptElements.FirstOrDefault() ?? elements.FirstOrDefault();

        return new A11yFindingDraft(
            AxeRuleId: g.AxeRuleId,
            PlatformRuleCode: g.Code,
            Impact: g.Impact is null ? null : (int)g.Impact.Value,
            Severity: (int)severity,
            Url: url,
            Selector: first is null ? null : string.Join(" ", first.Target),
            Evidence: first?.Html,
            Description: info?.Description ?? GenericDescription(g.Code),
            HelpUrl: info?.HelpUrl,
            NeedsManualReview: g.ReviewType == A11yReviewType.NeedsReview,
            ReviewType: g.ReviewType,
            Tags: BuildTags(info),
            ElementCount: g.TotalNodes,
            EvidenceJson: json,
            Fingerprint: Fingerprint(websiteId, url, g.Code, g.ReviewType));
    }

    private static string GenericDescription(string code) => code == UnmappedRuleCode
        ? "axe-core reported a rule that is not in the platform rule catalogue yet. A person should review it."
        : "Automated accessibility check. See the affected elements for details.";

    private static string BuildTags(AccessibilityRuleInfo? info)
    {
        if (info is null) return "[]";
        var tags = new List<string>();
        tags.AddRange(info.WcagCriteria.Select(c => $"wcag:{c}"));
        if (!string.IsNullOrEmpty(info.WcagLevel)) tags.Add($"level:{info.WcagLevel}");
        if (!string.IsNullOrEmpty(info.Principle)) tags.Add($"principle:{info.Principle}");
        if (info.IsBestPractice) tags.Add("best-practice");
        return JsonSerializer.Serialize(tags);
    }

    private static string SerializeEvidence(Group g, string axeVersion, List<SanitizedNode> elements, bool truncated,
        out List<SanitizedNode> kept)
    {
        kept = new List<SanitizedNode>(elements);
        var elementsTruncated = truncated;
        while (true)
        {
            var json = JsonSerializer.Serialize(new
            {
                schemaVersion = 1,
                source = "axe-core",
                axeVersion,
                axeRuleId = g.AxeRuleId,
                resultType = g.Incomplete ? "incomplete" : "violation",
                impact = g.Impact?.ToString().ToLowerInvariant(),
                elementCount = g.TotalNodes,
                elementsTruncated,
                elements = kept.Select(e => new { target = e.Target, html = e.Html, failureSummary = e.FailureSummary }),
                framesSkipped = 0
            }, EvidenceJson);

            if (Encoding.UTF8.GetByteCount(json) <= MaxEvidenceBytes || kept.Count == 0) return json;

            // Over the evidence cap: drop elements from the end and say so.
            kept.RemoveAt(kept.Count - 1);
            elementsTruncated = true;
        }
    }

    private static SanitizedNode SanitizeNode(AxeNode node, int maxHtml)
    {
        var target = new List<string>();
        CollectTarget(node.Target, target);
        var cleanTarget = target.Take(MaxTargetEntries).Select(t => Truncate(StripControl(t, keepWhitespace: false), MaxTargetChars)).ToList();

        return new SanitizedNode(
            cleanTarget,
            Truncate(StripControl(node.Html ?? string.Empty, keepWhitespace: false), maxHtml),
            string.IsNullOrWhiteSpace(node.FailureSummary)
                ? null
                : Truncate(StripControl(node.FailureSummary, keepWhitespace: true), MaxFailureSummaryChars));
    }

    private static void CollectTarget(JsonElement el, List<string> into)
    {
        switch (el.ValueKind)
        {
            case JsonValueKind.String:
                var s = el.GetString();
                if (!string.IsNullOrWhiteSpace(s)) into.Add(s);
                break;
            case JsonValueKind.Array:
                foreach (var child in el.EnumerateArray()) CollectTarget(child, into);
                break;
        }
    }

    private static string StripControl(string s, bool keepWhitespace)
    {
        var sb = new StringBuilder(s.Length);
        foreach (var c in s)
        {
            if (!char.IsControl(c) || (keepWhitespace && (c == '\n' || c == '\t'))) sb.Append(c);
        }

        return sb.ToString();
    }

    private static string Truncate(string s, int max) =>
        s.Length <= max ? s : s[..Math.Max(0, max - 1)] + "…";

    private static A11yImpact? HighestImpact(AxeRule rule)
    {
        var impact = AxeRuleMap.ParseImpact(rule.Impact);
        foreach (var node in rule.Nodes) impact = Max(impact, AxeRuleMap.ParseImpact(node.Impact));
        return impact;
    }

    private static A11yImpact? Max(A11yImpact? a, A11yImpact? b) =>
        a is null ? b : b is null ? a : (A11yImpact)Math.Max((int)a.Value, (int)b.Value);

    private static void Drop(Dictionary<string, int> dropped, string reason) =>
        dropped[reason] = dropped.GetValueOrDefault(reason) + 1;

    private sealed record SanitizedNode(IReadOnlyList<string> Target, string Html, string? FailureSummary);

    private sealed class Group
    {
        public Group(string axeRuleId, string code, string reviewType, bool incomplete, AccessibilityRuleInfo? info)
        {
            AxeRuleId = axeRuleId;
            Code = code;
            ReviewType = reviewType;
            Incomplete = incomplete;
            Info = info;
        }

        public string AxeRuleId { get; }
        public string Code { get; }
        public string ReviewType { get; }
        public bool Incomplete { get; }
        public AccessibilityRuleInfo? Info { get; }
        public A11yImpact? Impact { get; set; }
        public int TotalNodes { get; set; }
        public List<SanitizedNode> Elements { get; } = new();
    }
}
