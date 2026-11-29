using SpocOrbit.Platform.Application.Models.AuditHistory;
using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Application.AuditHistory;

/// <summary>
/// DG-ON-013 F1.5/F1.6: pure, deterministic issue lifecycle classification keyed by the stable finding fingerprint.
/// Never touches the user's review status (a reappearing issue keeps its prior decision) and returns only real changes.
/// GAP-18: a new issue's status is seeded from its finding's persisted status.
/// </summary>
public static class IssueLifecycleEngine
{
    /// <param name="present">Findings present in the audit being snapshotted.</param>
    /// <param name="existing">Current lifecycle state by fingerprint (any fingerprint may be missing = never seen).</param>
    /// <param name="resolvableAbsent">Non-resolved states whose fingerprint is absent from the audit and whose page was re-checked.</param>
    public static IReadOnlyList<LifecycleTransition> Evaluate(
        IReadOnlyList<LifecyclePresentIssue> present,
        IReadOnlyDictionary<string, LifecycleStateRow> existing,
        IReadOnlyList<LifecycleStateRow> resolvableAbsent,
        Guid websiteId, Guid crawlJobId, DateTimeOffset now)
    {
        var transitions = new List<LifecycleTransition>();

        foreach (var issue in present.OrderBy(p => p.Fingerprint, StringComparer.Ordinal))
        {
            if (!existing.TryGetValue(issue.Fingerprint, out var prior))
            {
                transitions.Add(new LifecycleTransition(new LifecycleStateRow
                {
                    WebsiteId = websiteId, Fingerprint = issue.Fingerprint, FindingId = issue.FindingId, RuleCode = issue.RuleCode,
                    // GAP-18: a first-seen issue starts from its finding's status (ignored in a tab before any snapshot = Ignored), never the legacy None.
                    PageUrl = issue.PageUrl, Classification = nameof(IssueLifecycleState.New),
                    ReviewStatus = issue.FindingStatus == 2 ? IssueStatuses.Ignored : IssueStatuses.Open,
                    FirstDetectedAt = now, LastDetectedAt = now, LastCrawlJobId = crawlJobId
                }, null, null, crawlJobId, null));
                continue;
            }

            var next = prior.Copy();
            next.FindingId = issue.FindingId;
            next.PageUrl = issue.PageUrl ?? prior.PageUrl;
            next.LastDetectedAt = now;
            next.LastCrawlJobId = crawlJobId;

            if (prior.Classification == nameof(IssueLifecycleState.Resolved))
            {
                next.Classification = nameof(IssueLifecycleState.Regressed);
                next.ReappearedAt = now;
            }
            else if (prior.Classification != nameof(IssueLifecycleState.Persistent))
            {
                next.Classification = nameof(IssueLifecycleState.Persistent); // New/Regressed seen again
            }
            else
            {
                continue; // Persistent stays Persistent: only last-detected moves, which is a set-based touch, not a transition.
            }

            transitions.Add(new LifecycleTransition(next, prior.Classification, prior.ReviewStatus, crawlJobId, null));
        }

        foreach (var gone in resolvableAbsent.Where(s => s.Classification != nameof(IssueLifecycleState.Resolved))
                     .OrderBy(s => s.Fingerprint, StringComparer.Ordinal))
        {
            var next = gone.Copy();
            next.Classification = nameof(IssueLifecycleState.Resolved);
            next.ResolvedAt = now;
            transitions.Add(new LifecycleTransition(next, gone.Classification, gone.ReviewStatus, crawlJobId, null));
        }

        return transitions;
    }
}
