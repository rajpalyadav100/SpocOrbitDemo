namespace SpocOrbit.Platform.Application.Models.AuditHistory;

// GAP-18: one issue status workflow. The user-settable status of an issue is stored once on seo_issue_lifecycle_state.review_status and mirrored
// into seo_findings.status (Ignored = 2, everything else = 0; Resolved = 1 is never written here) so the module tabs, Issue Lifecycle and reports agree.

/// <summary>GAP-18: the unified issue status set shared by every status endpoint, validator and tab.</summary>
public static class IssueStatuses
{
    public const string Open = "Open";
    public const string InReview = "InReview";
    public const string Accepted = "Accepted";
    public const string Ignored = "Ignored";

    /// <summary>Marked fixed by a user, not yet verified (unlike <see cref="Resolved"/>).</summary>
    public const string Fixed = "Fixed";

    /// <summary>Only follows a passed verification; never settable through a status endpoint.</summary>
    public const string Resolved = "Resolved";

    /// <summary>GAP-10: per-audit overlay accepted only by the Links &amp; Images and Structured Data endpoints; outside the unified status.</summary>
    public const string IgnoredThisRun = "IgnoredThisRun";

    /// <summary>Pre-GAP-18 lifecycle value; read and accepted as <see cref="Open"/>.</summary>
    public const string LegacyNone = "None";

    /// <summary>Values a member may set.</summary>
    public static readonly string[] Settable = { Open, InReview, Accepted, Ignored, Fixed };

    /// <summary>Values accepted as a lifecycle review-status filter (the legacy None is read as Open).</summary>
    public static readonly string[] Filterable = { Open, InReview, Accepted, Ignored, Fixed, LegacyNone };

    public const string SettableMessage = "Status must be Open, InReview, Accepted, Ignored or Fixed. Resolved is set only after a passed verification.";

    /// <summary>GAP-24: values a member may set on the Metadata, Technical SEO and Sitemaps endpoints (the unified set plus the per-audit overlay).</summary>
    public static readonly string[] SettableWithRunOverlay = { Open, InReview, Accepted, Ignored, Fixed, IgnoredThisRun };

    public const string SettableWithRunOverlayMessage =
        "Status must be Open, InReview, Accepted, Ignored, Fixed or IgnoredThisRun. Resolved is set only after a passed verification.";

    /// <summary>GAP-24: values a Metadata, Technical SEO or Sitemaps tab can show, and so accepts as a list or export filter.</summary>
    public static readonly string[] TabStatuses = { Open, InReview, Accepted, Ignored, Fixed, Resolved, IgnoredThisRun };

    /// <summary>Canonical name of a settable value (case-insensitive, legacy None = Open), or null when the value is not settable.</summary>
    public static string? Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        if (string.Equals(value, LegacyNone, StringComparison.OrdinalIgnoreCase)) return Open;
        return Settable.FirstOrDefault(s => string.Equals(s, value, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Canonical name of a stored lifecycle value (legacy or unknown values read as Open).</summary>
    public static string Canonical(string? stored) => Normalize(stored) ?? Open;

    /// <summary>The mirrored <c>seo_findings.status</c> value: Ignored = 2, every other unified status = 0 (open).</summary>
    public static int ToFindingStatus(string status) => status == Ignored ? 2 : 0;

    /// <summary>
    /// The status a module tab shows for a rule: Ignored when every persisted finding is ignored website-wide; then the GAP-10 per-audit overlay;
    /// then the shared lifecycle status (InReview, Accepted, Fixed); otherwise Open.
    /// </summary>
    public static string ForRule(bool ignoredForWebsite, string? reviewStatus, string? runStatus)
    {
        if (ignoredForWebsite) return Ignored;
        if (!string.IsNullOrEmpty(runStatus)) return runStatus;
        var review = Normalize(reviewStatus);
        return review is InReview or Accepted or Fixed ? review : Open;
    }
}

/// <summary>GAP-18: what a status change applies to: one finding (SEO tab, Issue Lifecycle) or every finding of a rule on the website (module tabs).</summary>
public sealed record IssueStatusTarget(Guid? FindingId, string? RuleCode)
{
    public static IssueStatusTarget ForFinding(Guid findingId) => new(findingId, null);
    public static IssueStatusTarget ForRule(string ruleCode) => new(null, ruleCode);
}

/// <summary>GAP-18: result of a status change. <see cref="Findings"/> counts the open or ignored findings the status applies to;
/// <see cref="Issues"/> counts lifecycle issues whose status actually changed.</summary>
public sealed record IssueStatusChangeDto(string Status, int Findings, int Issues);

/// <summary>GAP-18: findings (by persisted status) and lifecycle issues matched by an <see cref="IssueStatusTarget"/>.</summary>
public sealed class IssueStatusTargetCountsRow
{
    public int OpenFindings { get; set; }
    public int ResolvedFindings { get; set; }
    public int IgnoredFindings { get; set; }
    public int Issues { get; set; }
}

/// <summary>GAP-24: persisted findings of one rule on the website and the unified status shared by its lifecycle issues (Metadata, Technical SEO, Sitemaps).</summary>
public sealed class OnPageRuleStatusRow
{
    public string RuleCode { get; set; } = string.Empty;
    public int OpenCount { get; set; }
    public int ResolvedCount { get; set; }
    public int IgnoredCount { get; set; }

    /// <summary>The unified status shared by every lifecycle issue of the rule, or null when they differ or none exists yet.</summary>
    public string? ReviewStatus { get; set; }
}

/// <summary>GAP-24: result of a status change on a Metadata, Technical SEO or Sitemaps issue.</summary>
public sealed record OnPageIssueStatusUpdateDto(Guid IssueId, string RuleCode, string Status, int UpdatedFindings);

/// <summary>GAP-18: rows changed by one status write.</summary>
public sealed class IssueStatusApplyRow
{
    public int Findings { get; set; }
    public int Issues { get; set; }
}
