using System.Text.Json;
using SpocOrbit.Platform.Application.Accessibility;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.Accessibility;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Domain.Constants;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Domain.Exceptions;

namespace SpocOrbit.Platform.Application.Services;

/// <summary>Read side of the accessibility scanner plus the finding status update. Every method scopes by the
/// caller's organization; another tenant's website, finding or crawl job is a NotFound (404). Results are
/// automated findings only — nothing here reports a compliance, certification or score claim.</summary>
public sealed class AccessibilityService : IAccessibilityService
{
    private static readonly string[] Principles = { "Perceivable", "Operable", "Understandable", "Robust" };
    private static readonly string[] WcagLevels = { "A", "AA", "AAA", "BestPractice" };

    private readonly IAccessibilityFindingRepository _findings;
    private readonly IAccessibilityPageRepository _pages;
    private readonly IAccessibilityRuleCatalog _rules;
    private readonly IWebsiteRepository _websites;
    private readonly ICrawlJobRepository _jobs;
    private readonly IEntitlementService _entitlements;
    private readonly AccessibilityOptions _options;

    public AccessibilityService(IAccessibilityFindingRepository findings, IAccessibilityPageRepository pages,
        IAccessibilityRuleCatalog rules, IWebsiteRepository websites, ICrawlJobRepository jobs,
        IEntitlementService entitlements, AccessibilityOptions options)
    {
        _findings = findings;
        _pages = pages;
        _rules = rules;
        _websites = websites;
        _jobs = jobs;
        _entitlements = entitlements;
        _options = options;
    }

    public async Task<A11yFindingsResponse> ListFindingsAsync(Guid organizationId, Guid websiteId, A11yFindingFilter filter,
        int page, int pageSize, CancellationToken ct = default)
    {
        await EnsureWebsiteAsync(organizationId, websiteId, ct);
        Validate(filter);

        var jobId = filter.CrawlJobId is { } requested
            ? await EnsureJobAsync(organizationId, websiteId, requested, ct)
            : await LatestCompletedJobIdAsync(organizationId, websiteId, ct);

        var effective = filter with { CrawlJobId = jobId };
        var paging = new PageRequest { Page = page, PageSize = pageSize };

        var (rows, total) = await _findings.ListPagedAsync(organizationId, websiteId, effective, paging, ct);
        var summary = await _findings.GetCountsAsync(organizationId, websiteId, jobId, ct);

        return new A11yFindingsResponse(summary, rows.Select(ToDto).ToList(), paging.Page, paging.PageSize, total);
    }

    public async Task<AccessibilitySummaryDto> GetSummaryAsync(Guid organizationId, Guid websiteId, Guid? crawlJobId,
        CancellationToken ct = default)
    {
        await EnsureWebsiteAsync(organizationId, websiteId, ct);

        var entitled = await _entitlements.IsFeatureEnabledAsync(organizationId, FeatureCodes.AccessibilityScan, ct);
        var entitlement = new A11yEntitlementDto(entitled, entitled ? null : FeatureCodes.AccessibilityScan);

        var jobId = crawlJobId is { } requested
            ? await EnsureJobAsync(organizationId, websiteId, requested, ct)
            : await LatestCompletedJobIdAsync(organizationId, websiteId, ct);

        if (!entitled || jobId is null)
            return EmptySummary(websiteId, jobId, entitlement);

        var groups = await _findings.GetSummaryGroupsAsync(organizationId, websiteId, jobId.Value, ct);
        var top = await _findings.GetTopRulesAsync(organizationId, websiteId, jobId.Value, 5, ct);
        var statuses = await _pages.GetStatusCountsAsync(organizationId, websiteId, jobId.Value, ct);
        var meta = await _pages.GetScanMetaAsync(organizationId, websiteId, jobId.Value, ct);

        // Only Automated findings feed issue totals; NeedsReview is counted separately.
        var automated = groups.Where(g => g.ReviewType == A11yReviewType.Automated).ToList();
        var bySeverity = new Dictionary<string, int>();
        foreach (var severity in System.Enum.GetValues<A11ySeverity>().OrderByDescending(s => (int)s))
            bySeverity[severity.ToString()] = automated.Where(g => g.Severity == (int)severity).Sum(g => g.FindingCount);

        var byPrinciple = Principles.ToDictionary(p => p, p => automated.Where(g => g.Principle == p).Sum(g => g.FindingCount));
        byPrinciple["BestPractice"] = automated.Where(g => g.IsBestPractice).Sum(g => g.FindingCount);

        var byLevel = WcagLevels.Where(l => l != "BestPractice")
            .ToDictionary(l => l, l => automated.Where(g => g.WcagLevel == l).Sum(g => g.FindingCount));
        byLevel["BestPractice"] = automated.Where(g => g.IsBestPractice).Sum(g => g.FindingCount);

        return new AccessibilitySummaryDto(
            websiteId, jobId, meta?.ScannedAt, meta?.AxeVersion, entitlement,
            PagesScanned: statuses.Where(s => s.A11yStatus == A11yScanStatus.Scanned).Sum(s => s.PageCount),
            PagesFailed: statuses.Where(s => s.A11yStatus == A11yScanStatus.Failed).Sum(s => s.PageCount),
            PagesSkipped: statuses.Where(s => s.A11yStatus.StartsWith("Skipped", StringComparison.Ordinal)).Sum(s => s.PageCount),
            AutomatedIssueCount: automated.Sum(g => g.FindingCount),
            NeedsReviewCount: groups.Where(g => g.ReviewType == A11yReviewType.NeedsReview).Sum(g => g.FindingCount),
            AffectedElementCount: automated.Sum(g => g.ElementCount),
            BySeverity: bySeverity,
            ByPrinciple: byPrinciple,
            ByWcagLevel: byLevel,
            TopRules: top.Select(t => new A11yTopRuleDto(t.PlatformRuleCode, t.Title ?? t.PlatformRuleCode, t.FindingCount, t.ElementCount)).ToList(),
            Disclaimer: _options.DisclaimerText);
    }

    public async Task<A11yFindingDetailDto> GetFindingAsync(Guid organizationId, Guid websiteId, Guid findingId,
        CancellationToken ct = default)
    {
        await EnsureWebsiteAsync(organizationId, websiteId, ct);

        var row = await _findings.GetDetailAsync(organizationId, websiteId, findingId, ct)
            ?? throw new NotFoundException("A11yFinding", findingId);

        var ruleSet = await _rules.GetAsync(ct);
        var info = ruleSet.FindByAxeRuleId(row.AxeRuleId);
        var criteria = info?.WcagCriteria ?? Array.Empty<string>();

        var rule = new A11yRuleInfoDto(row.PlatformRuleCode, row.AxeRuleId, info?.Title ?? row.PlatformRuleCode,
            info?.Description ?? row.Description, criteria, info?.WcagLevel, info?.Principle, info?.IsBestPractice ?? false);

        var (elements, truncated, axeVersion) = ParseEvidence(row);

        return new A11yFindingDetailDto(
            row.Id, websiteId, row.CrawlJobId, row.Url, ((A11ySeverity)row.Severity).ToString(), row.ReviewType,
            ((FindingStatus)row.Status).ToString(), rule, row.ElementCount ?? elements.Count, truncated, elements,
            axeVersion, row.LastSeenAt,
            new A11yGuidanceDto(info?.HelpUrl ?? row.HelpUrl, WcagCatalog.LinksFor(criteria), info?.FixGuidanceKey, FixCenterAvailable: false),
            _options.DisclaimerText);
    }

    public async Task<IReadOnlyList<AccessibilityRuleDto>> ListRulesAsync(bool includeDisabled, CancellationToken ct = default)
    {
        var ruleSet = await _rules.GetAsync(ct);
        return ruleSet.All
            .Where(r => includeDisabled || r.IsEnabled)
            .GroupBy(r => r.PlatformRuleCode)
            .OrderBy(g => g.Key, StringComparer.Ordinal)
            .Select(g =>
            {
                var first = g.First();
                return new AccessibilityRuleDto(g.Key, g.Select(r => r.AxeRuleId).OrderBy(x => x, StringComparer.Ordinal).ToList(),
                    first.Title, first.Description, first.WcagCriteria, first.WcagLevel, first.Principle, first.IsBestPractice,
                    g.Any(r => r.AlwaysManualReview), g.Any(r => r.IsEnabled), first.HelpUrl);
            })
            .ToList();
    }

    public async Task<A11yScannedPagesResponse> ListScannedPagesAsync(Guid organizationId, Guid websiteId, Guid? crawlJobId,
        string? status, int page, int pageSize, CancellationToken ct = default)
    {
        await EnsureWebsiteAsync(organizationId, websiteId, ct);

        if (status is not null && !A11yScanStatus.All.Contains(status))
            throw ValidationError("status", $"Status must be one of: {string.Join(", ", A11yScanStatus.All)}.");

        var jobId = crawlJobId is { } requested
            ? await EnsureJobAsync(organizationId, websiteId, requested, ct)
            : await LatestCompletedJobIdAsync(organizationId, websiteId, ct);

        var paging = new PageRequest { Page = page, PageSize = pageSize };
        if (jobId is null) return new A11yScannedPagesResponse(Array.Empty<A11yScannedPageDto>(), paging.Page, paging.PageSize, 0);

        var (rows, total) = await _pages.ListAsync(organizationId, websiteId, jobId.Value, status, paging, ct);
        var items = rows.Select(r => new A11yScannedPageDto(r.CrawlPageId, r.Url, r.A11yStatus, r.DurationMs,
            r.ViolationCount ?? 0, r.IncompleteCount ?? 0, r.ErrorCode, r.ScannedAt)).ToList();

        return new A11yScannedPagesResponse(items, paging.Page, paging.PageSize, total);
    }

    public async Task<A11yFindingDto> UpdateFindingStatusAsync(Guid organizationId, Guid websiteId, Guid findingId,
        FindingStatus status, CancellationToken ct = default)
    {
        // DG-FIX-002 / BE-FIX-002: Resolved only comes from a passed verification (the handler also audits the attempt).
        if (status == FindingStatus.Resolved)
            throw new VerificationRequiredException(
                $"{VerificationRequiredException.ErrorCode}: a problem can only become Resolved after a passed verification.",
                $"/api/v1/problems/Accessibility/{findingId}/verifications");

        await EnsureWebsiteAsync(organizationId, websiteId, ct);

        var row = await _findings.UpdateStatusAsync(organizationId, websiteId, findingId, status, ct)
            ?? throw new NotFoundException("A11yFinding", findingId);

        return ToDto(row);
    }

    // ---- helpers ----

    private async Task EnsureWebsiteAsync(Guid organizationId, Guid websiteId, CancellationToken ct) =>
        _ = await _websites.GetAsync(organizationId, websiteId, ct) ?? throw new NotFoundException("Website", websiteId);

    private async Task<Guid> EnsureJobAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct)
    {
        var job = await _jobs.GetAsync(organizationId, crawlJobId, ct);
        if (job is null || job.WebsiteId != websiteId) throw new NotFoundException("CrawlJob", crawlJobId);
        return job.Id;
    }

    private async Task<Guid?> LatestCompletedJobIdAsync(Guid organizationId, Guid websiteId, CancellationToken ct)
    {
        var recent = await _jobs.ListByWebsiteAsync(organizationId, websiteId, 20, ct);
        return recent.FirstOrDefault(j => j.Status == (int)CrawlJobStatus.Completed)?.Id;
    }

    private static void Validate(A11yFindingFilter f)
    {
        if (f.ReviewType is not null && f.ReviewType != A11yReviewType.Automated && f.ReviewType != A11yReviewType.NeedsReview)
            throw ValidationError("reviewType", "reviewType must be Automated or NeedsReview.");
        if (f.WcagLevel is not null && !WcagLevels.Contains(f.WcagLevel))
            throw ValidationError("wcagLevel", $"wcagLevel must be one of: {string.Join(", ", WcagLevels)}.");
        if (f.Principle is not null && !Principles.Contains(f.Principle))
            throw ValidationError("principle", $"principle must be one of: {string.Join(", ", Principles)}.");
        if (f.Url is not null && (f.Url.Length < 2 || f.Url.Length > 200))
            throw ValidationError("url", "url filter must be 2-200 characters.");
    }

    private static ValidationException ValidationError(string field, string message) =>
        new(new Dictionary<string, string[]> { [field] = new[] { message } });

    private AccessibilitySummaryDto EmptySummary(Guid websiteId, Guid? jobId, A11yEntitlementDto entitlement) => new(
        websiteId, jobId, null, null, entitlement, 0, 0, 0, 0, 0, 0,
        System.Enum.GetValues<A11ySeverity>().ToDictionary(s => s.ToString(), _ => 0),
        Principles.Append("BestPractice").ToDictionary(p => p, _ => 0),
        WcagLevels.ToDictionary(l => l, _ => 0),
        Array.Empty<A11yTopRuleDto>(), _options.DisclaimerText);

    // Evidence is stored as JSON we wrote (schemaVersion 1); legacy rows fall back to the single selector/snippet.
    private static (List<A11yAffectedElementDto> Elements, bool Truncated, string? AxeVersion) ParseEvidence(A11yFindingRow row)
    {
        var elements = new List<A11yAffectedElementDto>();
        if (string.IsNullOrWhiteSpace(row.EvidenceJson))
        {
            if (row.Selector is not null || row.Evidence is not null)
                elements.Add(new A11yAffectedElementDto(row.Selector is null ? Array.Empty<string>() : new[] { row.Selector },
                    row.Evidence ?? string.Empty, null));
            return (elements, false, null);
        }

        try
        {
            using var doc = JsonDocument.Parse(row.EvidenceJson);
            var root = doc.RootElement;
            if (root.TryGetProperty("elements", out var list) && list.ValueKind == JsonValueKind.Array)
            {
                foreach (var e in list.EnumerateArray())
                {
                    var target = e.TryGetProperty("target", out var t) && t.ValueKind == JsonValueKind.Array
                        ? t.EnumerateArray().Select(x => x.GetString() ?? string.Empty).ToList()
                        : new List<string>();
                    var html = e.TryGetProperty("html", out var h) ? h.GetString() ?? string.Empty : string.Empty;
                    var summary = e.TryGetProperty("failureSummary", out var f) && f.ValueKind == JsonValueKind.String ? f.GetString() : null;
                    elements.Add(new A11yAffectedElementDto(target, html, summary));
                }
            }

            var truncated = root.TryGetProperty("elementsTruncated", out var tr) && tr.ValueKind == JsonValueKind.True;
            var version = root.TryGetProperty("axeVersion", out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
            return (elements, truncated, version);
        }
        catch (JsonException)
        {
            return (elements, false, null);
        }
    }

    private static A11yFindingDto ToDto(A11yFindingRow r) => new(
        r.Id, r.AxeRuleId, r.PlatformRuleCode, r.Impact is null ? null : ((A11yImpact)r.Impact).ToString(),
        ((A11ySeverity)r.Severity).ToString(), r.Url, r.Selector, r.Evidence, r.Description, r.HelpUrl,
        r.NeedsManualReview, ((FindingStatus)r.Status).ToString(), r.FirstSeenAt, r.LastSeenAt,
        r.ReviewType, r.ElementCount ?? 1);
}
