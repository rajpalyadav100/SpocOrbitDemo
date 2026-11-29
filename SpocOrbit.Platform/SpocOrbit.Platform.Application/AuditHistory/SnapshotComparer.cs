using SpocOrbit.Platform.Application.Models.AuditHistory;
using SpocOrbit.Platform.Application.Seo;
using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Application.AuditHistory;

/// <summary>
/// DG-ON-013 F1.4: pure comparison of two snapshots of the same website. Identity is the finding fingerprint (never the title).
/// An issue absent from the older snapshot is Regressed when it appears in a snapshot older than the "from" one
/// (it was resolved at "from" and came back); otherwise it is New.
/// </summary>
public static class SnapshotComparer
{
    private const int MaxPageChanges = 500;

    public static AuditComparisonResult Compare(
        SnapshotRow from, SnapshotRow to,
        IReadOnlyList<SnapshotIssueRow> fromIssues, IReadOnlyList<SnapshotIssueRow> toIssues,
        ISet<string> previouslySeenFingerprints,
        IReadOnlyList<SnapshotPageRow> fromPages, IReadOnlyList<SnapshotPageRow> toPages)
    {
        var fromByFp = fromIssues.GroupBy(i => i.Fingerprint, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
        var toByFp = toIssues.GroupBy(i => i.Fingerprint, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);

        var differ = !string.Equals(from.RuleSetVersion, to.RuleSetVersion, StringComparison.Ordinal);

        // GAP-05: across a rule-set change, the same check on the same page may be stored under a superseded code in the older audit
        // (SEO_TITLE_MISSING) and under its owner in the newer one (META-001). Match those by owner code + page so the check stays
        // Persistent instead of showing as Resolved + New.
        var fromByOwner = differ
            ? fromIssues.Where(i => SeoRuleOwnership.IsSuperseded(i.RuleCode) && !toByFp.ContainsKey(i.Fingerprint)).GroupBy(OwnerKey, StringComparer.Ordinal)
                .ToDictionary(g => g.Key, g => g.Select(i => i.Fingerprint).ToList(), StringComparer.Ordinal)
            : new Dictionary<string, List<string>>(StringComparer.Ordinal);
        var matchedByOwner = new HashSet<string>(StringComparer.Ordinal);

        var issues = new List<ComparedIssue>();
        foreach (var (fp, issue) in toByFp)
        {
            var persistent = fromByFp.ContainsKey(fp);
            if (!persistent && fromByOwner.Remove(OwnerKey(issue), out var oldFps))
            {
                matchedByOwner.UnionWith(oldFps); // every old alias of this check on this page (e.g. SEO_TITLE_MISSING and TECH-001)
                persistent = true;
            }
            var state = persistent ? IssueLifecycleState.Persistent
                : previouslySeenFingerprints.Contains(fp) ? IssueLifecycleState.Regressed
                : IssueLifecycleState.New;
            issues.Add(ToCompared(issue, state));
        }
        foreach (var (fp, issue) in fromByFp)
        {
            if (!toByFp.ContainsKey(fp) && !matchedByOwner.Contains(fp))
            {
                issues.Add(ToCompared(issue, IssueLifecycleState.Resolved));
            }
        }

        var ordered = issues
            .OrderBy(i => ClassificationOrder(i.Classification)).ThenBy(i => i.RuleCode, StringComparer.Ordinal)
            .ThenBy(i => i.PageUrl, StringComparer.Ordinal).ThenBy(i => i.Fingerprint, StringComparer.Ordinal).ToList();

        var totals = new ComparisonTotals(fromByFp.Count, toByFp.Count,
            ordered.Count(i => i.Classification == nameof(IssueLifecycleState.New)),
            ordered.Count(i => i.Classification == nameof(IssueLifecycleState.Resolved)),
            ordered.Count(i => i.Classification == nameof(IssueLifecycleState.Persistent)),
            ordered.Count(i => i.Classification == nameof(IssueLifecycleState.Regressed)));

        var partial = fromIssues.Count != from.TotalIssues || toIssues.Count != to.TotalIssues
                      || (from.PagesCrawled > 0 && fromPages.Count == 0) || (to.PagesCrawled > 0 && toPages.Count == 0);

        var warnings = new List<string>();
        if (differ)
        {
            warnings.Add($"The audits used different rule-set versions ({from.RuleSetVersion ?? "unknown"} vs {to.RuleSetVersion ?? "unknown"}); " +
                         "issues detected only by one version may appear as New or Resolved. Checks reported under a superseded rule code " +
                         "are matched to the rule that now owns them.");
        }
        if (partial)
        {
            warnings.Add("Some historical data is missing for one of the audits; the comparison is partial.");
        }

        return new AuditComparisonResult(to.WebsiteId, from.Id, to.Id, from.RuleSetVersion, to.RuleSetVersion, differ,
            warnings.Count == 0 ? null : string.Join(" ", warnings),
            partial ? AuditHistoryRules.Partial : AuditHistoryRules.Available, totals,
            ScoreDifferences(from, to), CategoryDifferences(fromIssues, toIssues), PageChanges(fromPages, toPages), ordered);
    }

    private static ComparedIssue ToCompared(SnapshotIssueRow i, IssueLifecycleState state) =>
        new(i.Fingerprint, i.RuleCode, i.Category, AuditHistoryRules.SeverityLabel(i.Severity), i.PageUrl, state.ToString(),
            SeoRuleOwnership.OwnerOf(i.RuleCode));

    private static string OwnerKey(SnapshotIssueRow i) => $"{SeoRuleOwnership.OwnerOf(i.RuleCode)}|{i.PageUrl}";

    private static int ClassificationOrder(string c) => c switch
    {
        nameof(IssueLifecycleState.Regressed) => 0,
        nameof(IssueLifecycleState.New) => 1,
        nameof(IssueLifecycleState.Persistent) => 2,
        _ => 3
    };

    private static IReadOnlyList<ScoreDifference> ScoreDifferences(SnapshotRow a, SnapshotRow b) => new[]
    {
        Score("overall", a.OverallScore, b.OverallScore), Score("technical", a.TechnicalScore, b.TechnicalScore),
        Score("content", a.ContentScore, b.ContentScore), Score("accessibility", a.AccessibilityScore, b.AccessibilityScore),
        Score("performance", a.PerformanceScore, b.PerformanceScore)
    };

    private static ScoreDifference Score(string metric, decimal? from, decimal? to) =>
        new(metric, from, to, from.HasValue && to.HasValue ? to - from : null);

    private static IReadOnlyList<CategoryDifference> CategoryDifferences(IReadOnlyList<SnapshotIssueRow> a, IReadOnlyList<SnapshotIssueRow> b)
    {
        static Dictionary<string, int> Count(IReadOnlyList<SnapshotIssueRow> rows) =>
            rows.GroupBy(r => r.Category ?? "Uncategorized", StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal);
        var ca = Count(a);
        var cb = Count(b);
        return ca.Keys.Union(cb.Keys, StringComparer.Ordinal).OrderBy(k => k, StringComparer.Ordinal)
            .Select(k => new CategoryDifference(k, ca.GetValueOrDefault(k), cb.GetValueOrDefault(k), cb.GetValueOrDefault(k) - ca.GetValueOrDefault(k)))
            .ToList();
    }

    private static PageChangeSummary PageChanges(IReadOnlyList<SnapshotPageRow> a, IReadOnlyList<SnapshotPageRow> b)
    {
        var fa = a.GroupBy(p => p.Url, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
        var fb = b.GroupBy(p => p.Url, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
        var changes = new List<PageChange>();
        int added = 0, removed = 0, status = 0, content = 0;

        foreach (var (url, page) in fb)
        {
            if (!fa.TryGetValue(url, out var old)) { added++; changes.Add(new PageChange(url, "Added")); continue; }
            if (old.StatusCode != page.StatusCode) { status++; changes.Add(new PageChange(url, "StatusChanged")); }
            else if (old.ContentHash is not null && page.ContentHash is not null && old.ContentHash != page.ContentHash)
            {
                content++;
                changes.Add(new PageChange(url, "ContentChanged"));
            }
        }
        foreach (var url in fa.Keys.Where(u => !fb.ContainsKey(u)))
        {
            removed++;
            changes.Add(new PageChange(url, "Removed"));
        }

        var items = changes.OrderBy(c => c.Url, StringComparer.Ordinal).Take(MaxPageChanges).ToList();
        return new PageChangeSummary(added, removed, status, content, changes.Count > MaxPageChanges, items);
    }
}
