namespace SpocOrbit.Platform.Application.Ports.Out;

/// <summary>GAP-10: modules whose issues can carry a per-audit status (stored in <c>seo_audit_issue_run_status.module</c>).</summary>
public static class AuditIssueModules
{
    public const string LinksImages = "LinksImages";
    public const string StructuredData = "StructuredData";

    // GAP-24 (V095 widens the module CHECK constraint).
    public const string Metadata = "Metadata";
    public const string TechnicalSeo = "TechnicalSeo";
    public const string Sitemaps = "Sitemaps";

    // GAP-34 (V099 widens the module CHECK constraint).
    public const string ContentAnalysis = "ContentAnalysis";
}

/// <summary>GAP-10: per-audit statuses stored for an issue (<c>seo_audit_issue_run_status.status</c>).</summary>
public static class AuditIssueRunStatuses
{
    public const string IgnoredThisRun = "IgnoredThisRun";
    public const string Fixed = "Fixed";
}

/// <summary>GAP-10: one per-audit status of a rule in a module.</summary>
public sealed class AuditIssueRunStatusRow
{
    public Guid AuditId { get; set; }
    public string RuleCode { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
}

/// <summary>
/// GAP-10: per-audit ("this run") status of a Links &amp; Images or Structured Data issue, kept apart from the website-wide status on <c>seo_findings</c>.
/// Every method filters <c>organization_id</c> and <c>website_id</c>.
/// </summary>
public interface IAuditIssueRunStatusRepository
{
    /// <summary>Inserts or replaces the status of the rule for one audit. Returns the rows affected.</summary>
    Task<int> UpsertAsync(Guid organizationId, Guid websiteId, Guid auditId, string module, string ruleCode, string status, CancellationToken ct = default);

    /// <summary>Removes the per-audit status of the rule, if any. Returns the rows removed.</summary>
    Task<int> DeleteAsync(Guid organizationId, Guid websiteId, Guid auditId, string module, string ruleCode, CancellationToken ct = default);

    /// <summary>Lists the per-audit statuses of the module for the given audits of the website.</summary>
    Task<IReadOnlyList<AuditIssueRunStatusRow>> ListForAuditsAsync(Guid organizationId, Guid websiteId, string module, IReadOnlyCollection<Guid> auditIds,
        CancellationToken ct = default);
}
