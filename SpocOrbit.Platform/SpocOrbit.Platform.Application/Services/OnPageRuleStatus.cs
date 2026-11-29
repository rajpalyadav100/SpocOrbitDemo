using SpocOrbit.Platform.Application.Models.AuditHistory;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Domain.Exceptions;

namespace SpocOrbit.Platform.Application.Services;

/// <summary>
/// GAP-24: the GAP-18 status workflow shared by the Metadata, Technical SEO, Sitemaps and (GAP-34) Content Analysis services (same rules as Structured Data). The unified statuses
/// (Open, InReview, Accepted, Ignored, Fixed) apply to the rule across the website; IgnoredThisRun is the GAP-10 per-audit overlay. Resolved only follows
/// a passed verification.
/// </summary>
internal static class OnPageRuleStatus
{
    /// <summary>Canonical settable name (case-insensitive), or a 422 when the value is Resolved or unknown.</summary>
    public static string Normalize(string? status)
    {
        if (string.Equals(status, IssueStatuses.IgnoredThisRun, StringComparison.OrdinalIgnoreCase)) return IssueStatuses.IgnoredThisRun;
        return IssueStatuses.Normalize(status)
               ?? throw new ValidationException(new Dictionary<string, string[]> { ["status"] = new[] { IssueStatuses.SettableWithRunOverlayMessage } });
    }

    /// <summary>
    /// Applies <paramref name="status"/> (already normalized) to the rule. Returns the open or ignored findings the unified status applies to
    /// (0 for the overlay, which changes no finding).
    /// </summary>
    public static async Task<int> ApplyAsync(IIssueStatusService issueStatus, IAuditIssueRunStatusRepository runStatuses, RuleStatusView view,
        Guid organizationId, Guid userId, Guid websiteId, Guid auditId, string module, string ruleCode, string status, CancellationToken ct)
    {
        if (status == IssueStatuses.IgnoredThisRun)
        {
            if (view.IgnoredForWebsite(ruleCode)) throw new ConflictException("This rule is ignored for the website. Reopen it first.");
            await runStatuses.UpsertAsync(organizationId, websiteId, auditId, module, ruleCode, status, ct);
            return 0;
        }

        var change = await issueStatus.SetIssueStatusAsync(organizationId, userId, websiteId, IssueStatusTarget.ForRule(ruleCode), status, ct);
        // A website-wide status supersedes this audit's overlay, so the tab shows what was just set.
        await runStatuses.DeleteAsync(organizationId, websiteId, auditId, module, ruleCode, ct);
        return change.Findings;
    }

    /// <summary>Loads the website-wide rule statuses and this audit's overlays of the module.</summary>
    public static async Task<RuleStatusView> LoadAsync(IReadOnlyList<OnPageRuleStatusRow> rules, IAuditIssueRunStatusRepository runStatuses,
        Guid organizationId, Guid websiteId, Guid auditId, string module, CancellationToken ct)
    {
        var runs = await runStatuses.ListForAuditsAsync(organizationId, websiteId, module, new[] { auditId }, ct);
        return new RuleStatusView(
            rules.GroupBy(r => r.RuleCode).ToDictionary(g => g.Key, g => g.First()),
            runs.Where(r => r.AuditId == auditId).GroupBy(r => r.RuleCode).ToDictionary(g => g.Key, g => g.First().Status));
    }
}

/// <summary>GAP-24: what a Metadata, Technical SEO or Sitemaps tab shows for each rule of one audit.</summary>
internal sealed class RuleStatusView
{
    private readonly IReadOnlyDictionary<string, OnPageRuleStatusRow> _rules;
    private readonly IReadOnlyDictionary<string, string> _runs;

    public RuleStatusView(IReadOnlyDictionary<string, OnPageRuleStatusRow> rules, IReadOnlyDictionary<string, string> runs)
    {
        _rules = rules;
        _runs = runs;
    }

    /// <summary>Every persisted finding of the rule is ignored (website-wide Ignore).</summary>
    public bool IgnoredForWebsite(string ruleCode) => _rules.GetValueOrDefault(ruleCode) is { IgnoredCount: > 0, OpenCount: 0 };

    /// <summary>Resolved when the audit has nothing affected; otherwise <see cref="IssueStatuses.ForRule"/> (website Ignored, overlay, unified, Open).</summary>
    public string For(string ruleCode, int affected) =>
        affected == 0
            ? IssueStatuses.Resolved
            : IssueStatuses.ForRule(IgnoredForWebsite(ruleCode), _rules.GetValueOrDefault(ruleCode)?.ReviewStatus, _runs.GetValueOrDefault(ruleCode));
}
