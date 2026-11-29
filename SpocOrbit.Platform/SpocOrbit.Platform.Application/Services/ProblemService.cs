using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using SpocOrbit.Platform.Application.Accessibility;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Fixes;
using SpocOrbit.Platform.Application.Models.Accessibility;
using SpocOrbit.Platform.Application.Models.Problems;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Application.Problems;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Domain.Exceptions;

namespace SpocOrbit.Platform.Application.Services;

public sealed class ProblemService : IProblemService
{
    // Change-status labels for the filter options (Unchanged reads as "Ongoing" to a person).
    private static readonly (string Value, string Label)[] ChangeLabels =
    {
        ("New", "New"), ("Regressed", "Regressed"), ("Unchanged", "Ongoing"), ("Baseline", "Found in first scan"),
        ("NotRechecked", "Not rechecked"), ("Resolved", "Resolved")
    };

    private readonly IProblemRepository _problems;
    private readonly IWebsiteRepository _websites;
    private readonly IProblemSummaryCache _cache;
    private readonly IAccessibilityRuleCatalog _rules;
    private readonly ProblemsOptions _options;
    private readonly AccessibilityOptions _a11yOptions;

    public ProblemService(IProblemRepository problems, IWebsiteRepository websites, IProblemSummaryCache cache,
        IAccessibilityRuleCatalog rules, ProblemsOptions options, AccessibilityOptions a11yOptions)
    {
        _problems = problems;
        _websites = websites;
        _cache = cache;
        _rules = rules;
        _options = options;
        _a11yOptions = a11yOptions;
    }

    public async Task<ProblemDashboardResponse> GetDashboardAsync(Guid organizationId, ProblemFilters filters,
        PageRequest page, CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();
        await EnsureWebsitesBelongToOrganizationAsync(organizationId, filters, ct);
        var effective = await WithTitleMatchesAsync(filters, ct);

        // Two queries (summary + page), not one, deliberately: the summary reflects the org-wide
        // counts regardless of pagination, while the page respects Page/PageSize — conflating them
        // would either paginate the summary or force the list to always fetch everything.
        var summaryRow = await _problems.GetSummaryAsync(organizationId, filters.WebsiteId, ct);
        var (rows, total) = await _problems.ListAsync(organizationId, effective, page, ProblemLimits.CountCap, ct);

        // The repository counts at most CountCap + 1 rows: one extra means "more than we show".
        var capped = total > ProblemLimits.CountCap;
        var totalCount = Math.Min(total, ProblemLimits.CountCap);

        var items = rows.Select(ToDto).ToList();
        var pagedResult = new PagedResult<ProblemDto>(items, page.Page, page.PageSize, totalCount);
        var summary = new ProblemSummaryDto(summaryRow.Total, summaryRow.New, summaryRow.Confirmed,
            summaryRow.Regressed, summaryRow.Resolved, summaryRow.Ignored,
            summaryRow.Errors, summaryRow.Warnings, summaryRow.Infos, summaryRow.Resolved);

        ProblemMetrics.RecordQuery("list", sw.ElapsedMilliseconds, !string.IsNullOrWhiteSpace(filters.Search), cacheHit: false);
        return new ProblemDashboardResponse(summary, pagedResult, capped);
    }

    public async Task<ProblemOverviewDto> GetOverviewAsync(Guid organizationId, ProblemFilters filters, CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();
        await EnsureWebsitesBelongToOrganizationAsync(organizationId, filters, ct);

        var (overview, cacheHit) = await _cache.GetOrCreateAsync(organizationId, FilterKey(filters),
            TimeSpan.FromSeconds(Math.Max(1, _options.SummaryCacheSeconds)), async () =>
            {
                var effective = await WithTitleMatchesAsync(filters, ct);
                var rows = await _problems.GetOverviewAsync(organizationId, effective, ct);
                return BuildOverview(rows);
            });

        ProblemMetrics.RecordQuery("summary", sw.ElapsedMilliseconds, !string.IsNullOrWhiteSpace(filters.Search), cacheHit);
        return overview;
    }

    public async Task<ProblemFilterOptionsDto> GetFilterOptionsAsync(Guid organizationId, CancellationToken ct = default)
    {
        var websites = (await _websites.ListAsync(organizationId, includeArchived: true, ct))
            .OrderBy(w => w.Name, StringComparer.OrdinalIgnoreCase)
            .Select(w => new WebsiteOptionDto(w.Id, w.Name, w.Status == (int)WebsiteStatus.Archived))
            .ToList();

        var categories = System.Enum.GetValues<ProblemSource>()
            .Select(s => new OptionDto(s.ToString(), s == ProblemSource.Seo ? "SEO" : s.ToString())).ToList();
        var severities = System.Enum.GetValues<ProblemSeverity>().OrderByDescending(s => (int)s)
            .Select(s => new OptionDto(s.ToString(), s.ToString())).ToList();
        var changes = ChangeLabels.Select(c => new OptionDto(c.Value, c.Label)).ToList();
        var statuses = System.Enum.GetValues<FindingStatus>()
            .Select(s => new OptionDto(s.ToString(), s == FindingStatus.Resolved ? "Verified fixed" : s.ToString())).ToList();

        var ruleSet = await _rules.GetAsync(ct);
        var rules = new Dictionary<string, RuleOptionDto>(StringComparer.Ordinal);
        foreach (var r in ruleSet.All.Where(r => r.IsEnabled))
            rules[r.PlatformRuleCode] = new RuleOptionDto(r.PlatformRuleCode, r.Title, nameof(ProblemSource.Accessibility));

        // SEO rules are not catalogued with titles, so the code is the title; accessibility codes without a
        // catalogue row (e.g. A11Y_UNMAPPED) are listed the same way.
        foreach (var row in await _problems.ListRuleCodesAsync(organizationId, ct))
            rules.TryAdd(row.RuleCode, new RuleOptionDto(row.RuleCode, row.RuleCode, row.Source));

        return new ProblemFilterOptionsDto(websites, categories, severities, changes, statuses,
            rules.Values.OrderBy(r => r.RuleCode, StringComparer.Ordinal).ToList());
    }

    public async Task<ProblemDetailDto> GetDetailAsync(Guid organizationId, ProblemSource source, Guid findingId,
        CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();

        // The repository itself filters by organization_id — a caller can never fetch another
        // tenant's finding by guessing/enumerating IDs, regardless of what's in the URL.
        var row = await _problems.GetDetailAsync(organizationId, source, findingId, ct)
            ?? throw new NotFoundException("Problem", findingId);

        var historyRows = await _problems.GetHistoryAsync(organizationId, row.WebsiteId, source, row.Fingerprint,
            Math.Max(1, _options.HistoryCrawls), ct);
        var history = historyRows.Select(h => new ProblemHistoryPointDto(h.CrawlJobId, h.CompletedAt, h.Detected)).ToList();

        var ruleSet = await _rules.GetAsync(ct);
        var isA11y = source == ProblemSource.Accessibility;
        var info = isA11y && row.AxeRuleId is not null ? ruleSet.FindByAxeRuleId(row.AxeRuleId) : null;

        var rule = new ProblemRuleInfoDto(row.RuleCode, info?.Title ?? row.RuleCode, info?.Description ?? row.Description,
            BuildTags(info));

        var detail = new ProblemDetailDto(row.Id, row.Source, row.WebsiteId, row.WebsiteName, row.RuleCode,
            row.Category, ((ProblemSeverity)row.Severity).ToString(), row.Url, row.Description,
            ((FindingStatus)row.Status).ToString(), ((ProblemStatus)row.ProblemStatus).ToString(),
            row.FirstSeenAt, row.LastSeenAt, row.Evidence, row.Selector, row.HelpUrl, row.Impact, row.NeedsManualReview,
            ChangeStatus: row.ChangeStatus,
            ChangeExplanation: ChangeExplanations.Build(row.ChangeStatus, row.FirstSeenAt, row.LastSeenAt, row.ConsecutiveCrawls, historyRows),
            ReviewType: row.ReviewType,
            Occurrences: row.Occurrences,
            ConsecutiveCrawls: row.ConsecutiveCrawls,
            IsCurrent: row.IsCurrent,
            Rule: rule,
            EvidenceType: isA11y ? "a11y.v1" : "seo.v1",
            EvidenceJson: isA11y ? row.EvidenceJson : null,
            History: history,
            Guidance: BuildGuidance(row, info),
            Disclaimer: isA11y ? _a11yOptions.DisclaimerText : null);

        ProblemMetrics.RecordQuery("detail", sw.ElapsedMilliseconds, hasSearch: false, cacheHit: false);
        return detail;
    }

    // ---- helpers ----

    /// <summary>Named websites must belong to the caller's organization. The error is the same whether an id is
    /// unknown or belongs to someone else, so it never reveals that another tenant's id exists.</summary>
    private async Task EnsureWebsitesBelongToOrganizationAsync(Guid organizationId, ProblemFilters filters, CancellationToken ct)
    {
        var named = new HashSet<Guid>(filters.WebsiteIds ?? Array.Empty<Guid>());
        if (filters.WebsiteId is { } single) named.Add(single);
        if (named.Count == 0) return;

        var owned = (await _websites.ListAsync(organizationId, includeArchived: true, ct)).Select(w => w.Id).ToHashSet();
        if (named.Any(id => !owned.Contains(id)))
        {
            throw new ValidationException(new Dictionary<string, string[]>
            {
                ["websiteId"] = new[] { "PROBLEMS.UNKNOWN_WEBSITE: one or more websites were not found." }
            });
        }
    }

    /// <summary>Search also matches rule titles; the titles live in the rule catalogue, so they are resolved to
    /// rule codes here and the query matches those codes.</summary>
    private async Task<ProblemFilters> WithTitleMatchesAsync(ProblemFilters filters, CancellationToken ct)
    {
        var search = filters.Search?.Trim();
        if (string.IsNullOrEmpty(search)) return filters;

        var ruleSet = await _rules.GetAsync(ct);
        var codes = ruleSet.All
            .Where(r => r.Title.Contains(search, StringComparison.OrdinalIgnoreCase))
            .Select(r => r.PlatformRuleCode).Distinct(StringComparer.Ordinal).ToList();

        return filters with { Search = search, TitleRuleCodes = codes };
    }

    private ProblemOverviewDto BuildOverview(ProblemOverviewRows rows)
    {
        var current = rows.Groups.Where(g => g.ChangeStatus != nameof(ComparisonClassification.Resolved)).ToList();

        var bySeverity = System.Enum.GetValues<ProblemSeverity>().OrderByDescending(s => (int)s)
            .ToDictionary(s => s.ToString(), s => current.Where(g => g.Severity == (int)s).Sum(g => g.ProblemCount));
        var byCategory = System.Enum.GetValues<ProblemSource>()
            .ToDictionary(s => s.ToString(), s => current.Where(g => g.Source == s.ToString()).Sum(g => g.ProblemCount));
        var byChange = System.Enum.GetValues<ComparisonClassification>()
            .ToDictionary(c => c.ToString(), c => rows.Groups.Where(g => g.ChangeStatus == c.ToString()).Sum(g => g.ProblemCount));

        var hasAccessibility = current.Any(g => g.Source == nameof(ProblemSource.Accessibility));

        return new ProblemOverviewDto(
            CurrentProblemCount: current.Sum(g => g.ProblemCount),
            BySeverity: bySeverity,
            ByCategory: byCategory,
            ByChange: byChange,
            NeedsReviewCount: current.Where(g => g.ReviewType == A11yReviewType.NeedsReview).Sum(g => g.ProblemCount),
            TopWebsites: rows.TopWebsites.Select(w => new WebsiteProblemCountDto(w.WebsiteId, w.WebsiteName, w.Errors, w.Warnings, w.Total)).ToList(),
            WebsitesWithProblems: rows.WebsitesWithProblems,
            WebsitesScanned: rows.Websites.Count(w => w.LastCompletedAt is not null),
            WebsitesNeverScanned: rows.Websites.Count(w => w.LastCompletedAt is null),
            LastScanCompletedAt: rows.Websites.Max(w => w.LastCompletedAt),
            Disclaimers: hasAccessibility ? new[] { _a11yOptions.DisclaimerText } : Array.Empty<string>(),
            GeneratedAt: DateTimeOffset.UtcNow);
    }

    private static string FilterKey(ProblemFilters f)
    {
        // Sort is irrelevant to counts; everything else changes the result, so it all goes into the key.
        var key = string.Join('|',
            f.WebsiteId, string.Join(',', (f.WebsiteIds ?? Array.Empty<Guid>()).OrderBy(x => x)),
            f.Source, string.Join(',', f.Sources ?? Array.Empty<ProblemSource>()), f.Category, f.Severity,
            string.Join(',', f.Severities ?? Array.Empty<ProblemSeverity>()), f.Status,
            string.Join(',', (f.Changes ?? Array.Empty<string>()).OrderBy(x => x, StringComparer.Ordinal)),
            string.Join(',', f.WorkflowStatuses ?? Array.Empty<FindingStatus>()),
            string.Join(',', (f.RuleCodes ?? Array.Empty<string>()).OrderBy(x => x, StringComparer.Ordinal)),
            f.ReviewType, f.Search?.Trim().ToLowerInvariant());
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)));
    }

    private static IReadOnlyList<string> BuildTags(AccessibilityRuleInfo? info)
    {
        if (info is null) return Array.Empty<string>();
        var tags = info.WcagCriteria.Select(c => $"wcag:{c}").ToList();
        if (!string.IsNullOrEmpty(info.WcagLevel)) tags.Add($"level:{info.WcagLevel}");
        if (!string.IsNullOrEmpty(info.Principle)) tags.Add($"principle:{info.Principle}");
        if (info.IsBestPractice) tags.Add("best-practice");
        return tags;
    }

    private static ProblemGuidanceDto BuildGuidance(ProblemDetailRow row, AccessibilityRuleInfo? info)
    {
        var links = new List<GuidanceLinkDto>();
        var helpUrl = info?.HelpUrl ?? row.HelpUrl;
        if (!string.IsNullOrEmpty(helpUrl)) links.Add(new GuidanceLinkDto("How to fix this", helpUrl));
        foreach (var wcag in WcagCatalog.LinksFor(info?.WcagCriteria ?? Array.Empty<string>()))
            links.Add(new GuidanceLinkDto($"Understanding WCAG {wcag.Criterion} {wcag.Title}", wcag.Url));

        var template = FixTemplateCatalog.Get(row.RuleCode);
        return new ProblemGuidanceDto(links, template?.TemplateKey ?? info?.FixGuidanceKey, template is not null);
    }

    private static ProblemDto ToDto(ProblemRow r) => new(
        r.Id, r.Source, r.WebsiteId, r.WebsiteName, r.RuleCode, r.Category,
        ((ProblemSeverity)r.Severity).ToString(), r.Url, r.Description,
        ((FindingStatus)r.Status).ToString(), ((ProblemStatus)r.ProblemStatus).ToString(),
        r.FirstSeenAt, r.LastSeenAt, r.ChangeStatus, r.ReviewType, r.Occurrences, r.ConsecutiveCrawls);
}
