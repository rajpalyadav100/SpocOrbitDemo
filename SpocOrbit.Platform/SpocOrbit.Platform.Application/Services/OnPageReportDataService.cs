using System.Text.Json;
using Microsoft.Extensions.Logging;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.AuditHistory;
using SpocOrbit.Platform.Application.Models.Content;
using SpocOrbit.Platform.Application.Models.LinksImages;
using SpocOrbit.Platform.Application.Models.Metadata;
using SpocOrbit.Platform.Application.Models.OnPageReports;
using SpocOrbit.Platform.Application.Models.PageFacts;
using SpocOrbit.Platform.Application.Models.Technical;
using SpocOrbit.Platform.Application.Models.Performance;
using SpocOrbit.Platform.Application.Models.Sitemap;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Application.Seo.Reports;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Domain.Exceptions;

namespace SpocOrbit.Platform.Application.Services;

/// <summary>
/// DG-ON-014 F1.3/F1.4: aggregates report sections from the existing On-Page services. Every call is pinned to the report's audit
/// (snapshot id + crawl job id), so a historical report never shows current website-wide findings. A section that cannot be read is
/// reported as Unavailable with a reason, a section cut at the row cap as Partial; missing metrics stay null.
/// The underlying list services return at most <see cref="Chunk"/> rows per call, so sections page through them up to the cap (Flow 1: 500 rows,
/// Flow 2 exports: the configured export cap).
/// </summary>
public sealed class OnPageReportDataService : IOnPageReportDataService
{
    private const int Rows = OnPageReportRules.MaxSectionRows;
    private const int Chunk = 100;

    private readonly IWebsiteRepository _websites;
    private readonly IAuditHistoryService _history;
    private readonly IMetadataAnalysisService _metadata;
    private readonly IContentAnalysisService _content;
    private readonly ILinksImagesService _links;
    private readonly ISitemapAuditService _sitemaps;
    private readonly IPerformanceService _performance;
    private readonly ITechnicalSeoService _technical;
    private readonly IPageFactsService _pageFacts;
    private readonly ILogger<OnPageReportDataService> _logger;

    public OnPageReportDataService(IWebsiteRepository websites, IAuditHistoryService history, IMetadataAnalysisService metadata,
        IContentAnalysisService content, ILinksImagesService links, ISitemapAuditService sitemaps, IPerformanceService performance,
        ITechnicalSeoService technical, IPageFactsService pageFacts, ILogger<OnPageReportDataService> logger)
    {
        _websites = websites;
        _history = history;
        _metadata = metadata;
        _content = content;
        _links = links;
        _sitemaps = sitemaps;
        _performance = performance;
        _technical = technical;
        _pageFacts = pageFacts;
        _logger = logger;
    }

    public async Task<OnPageReportDataDto> BuildAsync(OnPageReportRow report, OnPageReportStoredConfig config, CancellationToken ct = default)
    {
        var (website, snapshot) = await LoadContextAsync(report, ct);
        var sections = new List<OnPageReportSectionDto>();
        foreach (var key in config.Sections)
        {
            if (OnPageReportRules.TryParseSection(key, out var section))
            {
                sections.Add(await BuildCoreAsync(report, config, section, website.Name, website.Url, snapshot, Rows, ct));
            }
        }
        return Assemble(report, website, snapshot, sections);
    }

    public async Task<OnPageReportSectionDto> BuildSectionAsync(OnPageReportRow report, OnPageReportStoredConfig config, OnPageReportSection section, CancellationToken ct = default)
    {
        var (website, snapshot) = await LoadContextAsync(report, ct);
        return await BuildCoreAsync(report, config, section, website.Name, website.Url, snapshot, Rows, ct);
    }

    /// <summary>DG-ON-014 F2: the data of one export. The PDF summary takes every selected section with a small row cap; a CSV takes exactly one dataset.</summary>
    public async Task<OnPageReportDataDto> BuildForExportAsync(OnPageReportRow report, OnPageReportStoredConfig config, OnPageExportDataset dataset, int maxRows,
        CancellationToken ct = default)
    {
        var cap = Math.Max(1, maxRows);
        var (website, snapshot) = await LoadContextAsync(report, ct);
        var sections = new List<OnPageReportSectionDto>();

        if (dataset == OnPageExportDataset.ExecutiveSummary)
        {
            foreach (var key in config.Sections)
            {
                if (OnPageReportRules.TryParseSection(key, out var section))
                {
                    sections.Add(await BuildCoreAsync(report, config, section, website.Name, website.Url, snapshot, cap, ct));
                }
            }
        }
        else if (dataset == OnPageExportDataset.PageData)
        {
            sections.Add(await GuardAsync(report, "pageData", "Page Data", () => PageDataAsync(report, config, snapshot, cap, ct), ct));
        }
        else if (dataset == OnPageExportDataset.IssuesAndPages)
        {
            // The export dialog's CSV: the technical issues and the page data of the report in one file (each only when the report selected what it needs).
            if (config.Sections.Contains("technicalIssues", StringComparer.Ordinal))
            {
                sections.Add(await BuildCoreAsync(report, config, OnPageReportSection.TechnicalIssues, website.Name, website.Url, snapshot, cap, ct));
            }
            if (config.Sections.Contains("metadata", StringComparer.Ordinal) || config.Sections.Contains("content", StringComparer.Ordinal))
            {
                sections.Add(await GuardAsync(report, "pageData", "Page Data", () => PageDataAsync(report, config, snapshot, cap, ct), ct));
            }
        }
        else
        {
            sections.Add(await BuildCoreAsync(report, config, OnPageExportRules.SectionOf(dataset)!.Value, website.Name, website.Url, snapshot, cap, ct));
        }

        return Assemble(report, website, snapshot, sections);
    }

    // ---------------- context ----------------

    private OnPageReportDataDto Assemble(OnPageReportRow report, Models.Websites.WebsiteRow website, AuditSnapshotDetailDto snapshot, List<OnPageReportSectionDto> sections) =>
        new(OnPageReportRules.ReportSchemaVersion, report.Id, report.Name, report.ReportType, report.ExportFormat, website.Name, website.Url,
            AuditContext(report, snapshot), DateTimeOffset.UtcNow, sections, sections.Any(s => s.Status != OnPageReportRules.Available));

    private async Task<(Models.Websites.WebsiteRow Website, AuditSnapshotDetailDto Snapshot)> LoadContextAsync(OnPageReportRow report, CancellationToken ct)
    {
        var website = await _websites.GetAsync(report.OrganizationId, report.WebsiteId, ct) ?? throw new NotFoundException("Website", report.WebsiteId);
        var snapshot = await _history.GetSnapshotAsync(report.OrganizationId, report.WebsiteId, report.AuditSnapshotId, ct);
        return (website, snapshot);
    }

    private static OnPageReportAuditContextDto AuditContext(OnPageReportRow report, AuditSnapshotDetailDto snapshot) =>
        new(report.AuditSnapshotId, report.CrawlJobId, snapshot.Audit.Name, snapshot.Audit.CompletedAt ?? snapshot.Audit.CreatedAt,
            snapshot.Audit.RuleSetVersion ?? "unknown", CrawlScope(snapshot), snapshot.Audit.PagesScanned);

    /// <summary>Crawl scope from the stored execution metrics (discovered / crawled / skipped / failed pages).</summary>
    internal static string CrawlScope(AuditSnapshotDetailDto snapshot)
    {
        int? Read(string name) =>
            snapshot.Execution is { ValueKind: JsonValueKind.Object } e && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt32() : null;

        var discovered = Read("pagesDiscovered");
        var skipped = Read("pagesSkipped");
        var failed = Read("pagesFailed");
        var scope = discovered is null
            ? $"{snapshot.Audit.PagesScanned} pages crawled"
            : $"{snapshot.Audit.PagesScanned} of {discovered} discovered pages crawled";
        if (skipped is > 0) scope += $", {skipped} skipped";
        if (failed is > 0) scope += $", {failed} failed";
        return scope;
    }

    /// <summary>Pages through a list service (it returns at most <see cref="Chunk"/> rows per call) until <paramref name="cap"/> rows or the end.
    /// <paramref name="keep"/> drops rows after paging; the returned total is always the service's unfiltered total.</summary>
    private static async Task<(List<T> Items, long Total)> CollectAsync<T>(int cap, Func<int, int, Task<PagedResult<T>>> fetch, Func<T, bool>? keep = null)
    {
        var items = new List<T>();
        long total = 0;
        long fetched = 0;
        for (var page = 1; items.Count < cap; page++)
        {
            var result = await fetch(page, Chunk);
            total = result.TotalCount;
            if (result.Items.Count == 0) break;
            fetched += result.Items.Count;
            var rows = keep is null ? result.Items : result.Items.Where(keep).ToList();
            items.AddRange(rows.Take(cap - items.Count));
            if (fetched >= total) break;
        }
        return (items, total);
    }

    // ---------------- sections ----------------

    private async Task<OnPageReportSectionDto> BuildCoreAsync(OnPageReportRow report, OnPageReportStoredConfig config, OnPageReportSection section,
        string websiteName, string websiteUrl, AuditSnapshotDetailDto snapshot, int cap, CancellationToken ct)
    {
        var key = OnPageReportRules.SectionKey(section);
        var name = OnPageReportCatalog.SectionName(section);
        return await GuardAsync(report, key, name, () => section switch
        {
            OnPageReportSection.Summary => SummaryAsync(report, key, name, websiteName, websiteUrl, snapshot, ct),
            OnPageReportSection.TechnicalIssues => TechnicalAsync(report, config, key, name, cap, ct),
            OnPageReportSection.Metadata => MetadataAsync(report, config, key, name, cap, ct),
            OnPageReportSection.Content => ContentAsync(report, config, key, name, cap, ct),
            OnPageReportSection.Links => LinksAsync(report, config, key, name, cap, ct),
            OnPageReportSection.Sitemap => SitemapAsync(report, key, name, cap, ct),
            OnPageReportSection.Performance => PerformanceAsync(report, config, key, name, cap, ct),
            _ => Task.FromResult(Unavailable(key, name, "This section is not supported."))
        }, ct);
    }

    /// <summary>One failing section must not fail the whole report (F1.4 #5/#6): it is flagged and the rest is still delivered.</summary>
    private async Task<OnPageReportSectionDto> GuardAsync(OnPageReportRow report, string key, string name, Func<Task<OnPageReportSectionDto>> build, CancellationToken ct)
    {
        try
        {
            return await build();
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (NotFoundException)
        {
            return Unavailable(key, name, "No data exists for this section in the selected audit.");
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Report {ReportId} section {Section} could not be built", report.Id, key);
            return Unavailable(key, name, "This section could not be retrieved for the selected audit.");
        }
    }

    private static OnPageReportSectionDto Unavailable(string key, string name, string reason) =>
        new(key, name, OnPageReportRules.Unavailable, reason, 0, 0, null);

    private static OnPageReportSectionDto Result(string key, string name, int shown, long total, object data, string? note = null)
    {
        var truncated = total > shown;
        var reason = truncated ? $"Showing the first {shown} of {total} rows." : null;
        if (note is not null) reason = reason is null ? note : $"{reason} {note}";
        var status = truncated || note is not null ? OnPageReportRules.Partial : OnPageReportRules.Available;
        return new OnPageReportSectionDto(key, name, status, reason, shown, (int)Math.Min(total, int.MaxValue), data);
    }

    private static bool NotEvaluated(string? status) =>
        string.IsNullOrWhiteSpace(status) || status is "NotEvaluated" or "Pending" or "Running" or "Queued" or "NotRun";

    private async Task<OnPageReportSectionDto> SummaryAsync(OnPageReportRow report, string key, string name, string websiteName, string websiteUrl,
        AuditSnapshotDetailDto snapshot, CancellationToken ct)
    {
        var recommendations = await _history.ListSnapshotRecommendationsAsync(report.OrganizationId, report.WebsiteId, report.AuditSnapshotId, 1, 10, ct);

        var (critical, high) = await SplitSeverityAsync(report, snapshot, report.AuditSnapshotId, ct);
        var pages = snapshot.Audit.PagesScanned;
        var overall = OnPageScoring.OverallScore(pages, critical, high, snapshot.Severity.Medium, snapshot.Severity.Low);
        var previous = await PreviousOverallAsync(report, snapshot, ct);
        var sectionScores = await SectionScoresAsync(report, pages, ct);

        var limitations = new List<string>
        {
            "Scores are derived when the report is built (" + OnPageScoring.Method + "); an element without enough data is shown as unavailable.",
            "Critical = High-severity issues in the Indexability category (a page that cannot be indexed); the audit itself reports Critical and High together."
        };
        if (snapshot.Execution is { ValueKind: JsonValueKind.Object } e && e.TryGetProperty("stoppedEarlyNote", out var note) && note.ValueKind == JsonValueKind.String
            && !string.IsNullOrWhiteSpace(note.GetString()))
        {
            limitations.Add($"The crawl ended early: {note.GetString()}");
        }
        limitations.Add("Orphan pages are candidates, and external links are only checked up to the audit's validation limit.");

        var categoryScores = snapshot.Categories.Select(c => new ReportCategoryScoreDto(c.Category, null, c.Count)).ToList();
        var data = new ReportSummaryDto(websiteName, websiteUrl, report.AuditSnapshotId, snapshot.Audit.CompletedAt ?? snapshot.Audit.CreatedAt, CrawlScope(snapshot),
            pages, snapshot.Audit.TotalIssues, new ReportSeverityCountsDto(critical, high, snapshot.Severity.Medium, snapshot.Severity.Low),
            overall, categoryScores, recommendations.Items.Select(r => new ReportRecommendationDto(r.RuleCode, r.FixType, r.ConfidenceBand)).ToList(), limitations,
            previous?.Score, OnPageScoring.Change(overall, previous?.Score), previous?.Id, sectionScores, OnPageScoring.Method);
        return Result(key, name, 1, 1, data);
    }

    /// <summary>The audit's High findings in the Indexability category move to Critical (see <see cref="OnPageScoring"/>); the total is unchanged.</summary>
    private async Task<(int Critical, int High)> SplitSeverityAsync(OnPageReportRow report, AuditSnapshotDetailDto snapshot, Guid snapshotId, CancellationToken ct)
    {
        try
        {
            var page = await _history.ListSnapshotIssuesAsync(report.OrganizationId, report.WebsiteId, snapshotId,
                new SnapshotIssueFilter(1, 1, "High", OnPageScoring.CriticalCategory, null), ct);
            return OnPageScoring.SplitCritical(snapshot.Severity.Critical, snapshot.Severity.High, (int)Math.Min(page.TotalCount, int.MaxValue));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogInformation(ex, "Report {ReportId}: the Critical split was not available; the audit's counts are used", report.Id);
            return (snapshot.Severity.Critical, snapshot.Severity.High);
        }
    }

    /// <summary>The overall score of the website's previous completed audit (same formula), for the "vs previous" change; null for the first audit.</summary>
    private async Task<(decimal Score, Guid Id)?> PreviousOverallAsync(OnPageReportRow report, AuditSnapshotDetailDto current, CancellationToken ct)
    {
        try
        {
            var list = await _history.ListHistoryAsync(report.OrganizationId, report.WebsiteId,
                new AuditHistoryFilter(1, 10, null, "Completed", null, null, current.Audit.CreatedAt, "created", "desc"), ct);
            var previous = list.Items.FirstOrDefault(i => i.SnapshotId != report.AuditSnapshotId && i.CreatedAt < current.Audit.CreatedAt);
            if (previous is null) return null;

            var snapshot = await _history.GetSnapshotAsync(report.OrganizationId, report.WebsiteId, previous.SnapshotId, ct);
            var (critical, high) = await SplitSeverityAsync(report, snapshot, previous.SnapshotId, ct);
            return (OnPageScoring.OverallScore(snapshot.Audit.PagesScanned, critical, high, snapshot.Severity.Medium, snapshot.Severity.Low), previous.SnapshotId);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogInformation(ex, "Report {ReportId}: the previous audit score was not available", report.Id);
            return null;
        }
    }

    /// <summary>The six section scores from each analysis's own summary (one cheap call each). A section that was not analyzed or cannot be read scores null.</summary>
    private async Task<IReadOnlyList<ReportSectionScoreDto>> SectionScoresAsync(OnPageReportRow report, int pages, CancellationToken ct)
    {
        var (org, web, audit) = (report.OrganizationId, report.WebsiteId, report.CrawlJobId);

        async Task<ReportSectionScoreDto> One(OnPageReportSection section, string basis, Func<Task<decimal?>> score)
        {
            try
            {
                return new ReportSectionScoreDto(OnPageReportRules.SectionKey(section), OnPageReportCatalog.SectionName(section), await score(), basis);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogInformation(ex, "Report {ReportId}: the {Section} score was not available", report.Id, section);
                return new ReportSectionScoreDto(OnPageReportRules.SectionKey(section), OnPageReportCatalog.SectionName(section), null, basis);
            }
        }

        return new[]
        {
            await One(OnPageReportSection.TechnicalIssues, "Issue density: errors, warnings and info per analyzed page", async () =>
            {
                var s = await _technical.GetSummaryAsync(org, web, audit, ct);
                return NotEvaluated(s.Status) ? null : OnPageScoring.TechnicalScore(s.PagesAnalyzed, s.Errors, s.Warnings, s.Info);
            }),
            await One(OnPageReportSection.Metadata, "Average coverage of title, meta description and H1", async () =>
            {
                var s = await _metadata.GetSummaryAsync(org, web, audit, ct);
                return NotEvaluated(s.Status) ? null : OnPageScoring.MetadataScore(s.TotalPagesAnalyzed, s.PagesWithTitle, s.PagesWithMetaDescription, s.PagesWithH1);
            }),
            await One(OnPageReportSection.Content, "The audit's content quality score", async () =>
            {
                var s = await _content.GetSummaryAsync(org, web, audit, ct);
                return NotEvaluated(s.Status) ? null : OnPageScoring.ContentScore(s.ContentQualityScore);
            }),
            await One(OnPageReportSection.Links, "Healthy internal links minus orphan candidates", async () =>
            {
                var s = await _links.GetSummaryAsync(org, web, audit, ct);
                return NotEvaluated(s.Status) ? null : OnPageScoring.LinksScore(s.TotalInternalLinks, s.BrokenInternalLinks, s.RedirectingInternalLinks, s.OrphanPageCandidates, pages);
            }),
            await One(OnPageReportSection.Sitemap, "Valid sitemap URLs (warnings count half)", async () =>
            {
                var s = await _sitemaps.GetSummaryAsync(org, web, audit, ct);
                return NotEvaluated(s.ProcessingStatus) ? null : OnPageScoring.SitemapScore(s.TotalSitemapUrls, s.ValidUrls, s.WarningUrls);
            }),
            await One(OnPageReportSection.Performance, "Average provider score of the measured devices", async () =>
            {
                var perf = (await _performance.ListAuditsAsync(org, web, ct)).Where(a => a.CrawlJobId == report.CrawlJobId).OrderByDescending(a => a.RequestedAt).FirstOrDefault();
                if (perf is null) return null;
                var o = await _performance.GetOverviewAsync(org, web, perf.Id, ct);
                return OnPageScoring.PerformanceScore(o.AverageScoreMobile, o.AverageScoreDesktop);
            })
        };
    }

    private async Task<OnPageReportSectionDto> TechnicalAsync(OnPageReportRow report, OnPageReportStoredConfig config, string key, string name, int cap, CancellationToken ct)
    {
        // Critical = High in the Indexability category (see OnPageScoring). The audit filters know High/Medium/Low only, so the filter is translated.
        var wantCritical = string.Equals(config.Severity, "Critical", StringComparison.OrdinalIgnoreCase);
        var wantHigh = string.Equals(config.Severity, "High", StringComparison.OrdinalIgnoreCase);
        var severity = wantCritical ? "High" : config.Severity;
        var category = config.Category;
        if (wantCritical)
        {
            if (!string.IsNullOrWhiteSpace(category) && !OnPageScoring.IsCriticalCategory(category))
            {
                return Result(key, name, 0, 0, new List<ReportTechnicalIssueDto>());
            }
            category = OnPageScoring.CriticalCategory;
        }

        Func<SnapshotIssueDto, bool>? keep = wantHigh ? (i => !OnPageScoring.IsCriticalCategory(i.Category)) : null;
        var (rows, total) = await CollectAsync(cap, (p, s) => _history.ListSnapshotIssuesAsync(report.OrganizationId, report.WebsiteId, report.AuditSnapshotId,
            new SnapshotIssueFilter(p, s, severity, category, config.PageScope), ct), keep);

        if (wantHigh && (string.IsNullOrWhiteSpace(category) || OnPageScoring.IsCriticalCategory(category)))
        {
            // High excludes what the report calls Critical: take it off the total as well.
            var critical = await _history.ListSnapshotIssuesAsync(report.OrganizationId, report.WebsiteId, report.AuditSnapshotId,
                new SnapshotIssueFilter(1, 1, "High", OnPageScoring.CriticalCategory, config.PageScope), ct);
            total = Math.Max(0, total - critical.TotalCount);
        }

        // Rule title, evidence, recommendation and status come from the technical evaluation of the same crawl job, joined by rule code.
        var rules = new Dictionary<string, TechnicalFindingDto>(StringComparer.OrdinalIgnoreCase);
        try
        {
            var (findings, _) = await CollectAsync(1000, (p, s) => _technical.ListFindingsAsync(report.OrganizationId, report.WebsiteId, report.CrawlJobId,
                new TechnicalFindingFilter(null, null, null, null, null), p, s, ct));
            foreach (var finding in findings) rules.TryAdd(finding.RuleCode, finding);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogInformation(ex, "Report {ReportId}: technical rule details were not available for the issue list", report.Id);
        }

        var items = rows.Select(i =>
        {
            rules.TryGetValue(i.RuleCode, out var rule);
            return new ReportTechnicalIssueDto(i.FindingId, i.RuleCode, rule?.RuleName ?? i.RuleCode, i.Description, i.Category, OnPageScoring.SeverityLabel(i.Severity, i.Category),
                i.PageUrl, rule?.Evidence, rule?.Recommendation, rule?.Status ?? "Open");
        }).ToList();
        var note = items.Count > 0 && rules.Count == 0 ? "Rule titles, evidence and recommended actions are unavailable because the technical analysis was not run for this audit." : null;
        return Result(key, name, items.Count, total, items, note);
    }

    /// <summary>Per-URL page facts (meta description, H1 count) of the audit, or null when extraction was not run or could not be read.</summary>
    private async Task<Dictionary<string, PageFactListItemDto>?> LoadPageFactsAsync(OnPageReportRow report, int cap, CancellationToken ct)
    {
        try
        {
            var (facts, _) = await CollectAsync(cap, (p, s) => _pageFacts.ListAsync(report.OrganizationId, report.WebsiteId, report.CrawlJobId, null, null, null, null, null, false, p, s, ct));
            if (facts.Count == 0) return null;
            var map = new Dictionary<string, PageFactListItemDto>(StringComparer.OrdinalIgnoreCase);
            foreach (var fact in facts) map.TryAdd(fact.Url, fact);
            return map;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogInformation(ex, "Report {ReportId}: page facts were not available", report.Id);
            return null;
        }
    }

    /// <summary>The metadata elements a page lacks: "None" when every checked element exists, null (unknown) when the facts needed were not extracted.</summary>
    internal static string? MissingMetadata(string? title, PageFactListItemDto? facts)
    {
        var missing = new List<string>();
        if (string.IsNullOrWhiteSpace(title)) missing.Add("title");
        if (facts is not null)
        {
            if (string.IsNullOrWhiteSpace(facts.MetaDescription)) missing.Add("meta description");
            if (facts.H1Count == 0) missing.Add("H1");
        }
        return missing.Count > 0 ? string.Join(", ", missing) : facts is not null ? "None" : null;
    }

    private async Task<OnPageReportSectionDto> MetadataAsync(OnPageReportRow report, OnPageReportStoredConfig config, string key, string name, int cap, CancellationToken ct)
    {
        var (org, web, audit) = (report.OrganizationId, report.WebsiteId, report.CrawlJobId);
        var summary = await _metadata.GetSummaryAsync(org, web, audit, ct);
        if (NotEvaluated(summary.Status)) return Unavailable(key, name, "Metadata analysis has not been completed for this audit.");

        var (pages, pageTotal) = await CollectAsync(cap, (p, s) => _metadata.ListPagesAsync(org, web, audit, new MetadataPageFilter(config.PageScope, null, null, null, null), p, s, ct));
        var (issues, _) = await CollectAsync(cap, (p, s) => _metadata.ListIssuesAsync(org, web, audit, new MetadataIssueFilter(null, null, null, null, null, null), p, s, ct));
        var facts = await LoadPageFactsAsync(report, cap, ct);
        PageFactListItemDto? FactsOf(string url) => facts is not null && facts.TryGetValue(url, out var f) ? f : null;
        var data = new ReportMetadataDto(summary.TotalPagesAnalyzed, summary.PagesWithTitle, summary.PagesWithMetaDescription, summary.PagesWithH1,
            summary.TotalMetadataIssues + summary.TotalHeadingIssues,
            pages.Select(p => new ReportMetadataPageDto(p.Url, p.Title, p.CanonicalUrl, p.Indexability, p.IssueCount, FactsOf(p.Url)?.MetaDescription,
                FactsOf(p.Url)?.H1Count, MissingMetadata(p.Title, FactsOf(p.Url)))).ToList(),
            issues.Select(i => new ReportIssueRowDto(i.RuleCode, i.RuleName, i.Category, i.Severity, i.AffectedPages, i.SampleEvidence, i.Recommendation)).ToList());
        return Result(key, name, data.Pages.Count, pageTotal, data, facts is null ? "Meta description and H1 columns are unavailable because page facts were not extracted for this audit." : null);
    }

    private async Task<OnPageReportSectionDto> ContentAsync(OnPageReportRow report, OnPageReportStoredConfig config, string key, string name, int cap, CancellationToken ct)
    {
        var (org, web, audit) = (report.OrganizationId, report.WebsiteId, report.CrawlJobId);
        var summary = await _content.GetSummaryAsync(org, web, audit, ct);
        if (NotEvaluated(summary.Status)) return Unavailable(key, name, "Content analysis has not been completed for this audit.");

        var (pages, pageTotal) = await CollectAsync(cap, (p, s) => _content.ListPagesAsync(org, web, audit, new ContentPageFilter(config.PageScope, null, null, null), p, s, ct));
        var (issues, _) = await CollectAsync(cap, (p, s) => _content.ListIssuesAsync(org, web, audit, new ContentIssueFilter(null, null, null, null, null), p, s, ct));
        var facts = await LoadPageFactsAsync(report, cap, ct);
        var data = new ReportContentDto(summary.TotalPagesAnalyzed, summary.ThinContentPages, summary.ContentQualityScore,
            pages.Select(p => new ReportContentPageDto(p.Url, p.WordCount, p.QualityScore, p.PageType, p.IssueCount,
                facts is not null && facts.TryGetValue(p.Url, out var f) ? f.H1Count : null)).ToList(),
            issues.Select(i => new ReportIssueRowDto(i.RuleCode, i.RuleName, i.Category, i.Severity, i.AffectedPages, i.SampleEvidence, i.Recommendation)).ToList());
        return Result(key, name, data.Pages.Count, pageTotal, data, facts is null ? "The H1 column is unavailable because page facts were not extracted for this audit." : null);
    }

    private async Task<OnPageReportSectionDto> LinksAsync(OnPageReportRow report, OnPageReportStoredConfig config, string key, string name, int cap, CancellationToken ct)
    {
        var (org, web, audit) = (report.OrganizationId, report.WebsiteId, report.CrawlJobId);
        var summary = await _links.GetSummaryAsync(org, web, audit, ct);
        if (NotEvaluated(summary.Status)) return Unavailable(key, name, "Link analysis has not been completed for this audit.");

        var (links, linkTotal) = await CollectAsync(cap, (p, s) => _links.ListInternalLinksAsync(org, web, audit, new LinksImagesLinkFilter(config.PageScope, null, null, null), p, s, ct));
        var (issues, _) = await CollectAsync(cap, (p, s) => _links.ListIssuesAsync(org, web, audit, new LinksImagesIssueFilter(null, "Link", null, null, null, null), p, s, ct));

        var notes = new List<string>();
        var external = await BrokenExternalAsync(org, web, audit, cap, ct);
        if (external is null) notes.Add("External link checks are unavailable for this audit.");
        else if (external.Value.NotChecked > 0) notes.Add($"{external.Value.NotChecked} external link(s) were not checked (the audit's validation limit).");

        var orphans = await OrphanPagesAsync(org, web, audit, ct);
        if (orphans is null) notes.Add("The orphan page list is unavailable for this audit.");
        else if (summary.OrphanPageCandidates > orphans.Count) notes.Add($"Showing {orphans.Count} of {summary.OrphanPageCandidates} orphan page candidates.");
        notes.Add("Orphan pages are candidates only.");

        var data = new ReportLinksDto(summary.TotalInternalLinks, summary.OutgoingLinks, summary.BrokenInternalLinks, summary.RedirectingInternalLinks,
            summary.OrphanPageCandidates,
            links.Select(ToReportLink).ToList(),
            issues.Select(i => new ReportIssueRowDto(i.RuleCode, i.RuleName, i.Category, i.Severity, i.AffectedPages, i.SampleEvidence, i.Recommendation)).ToList(),
            external?.Broken, external?.NotChecked, external?.Rows, orphans);
        return Result(key, name, data.Links.Count, linkTotal, data, string.Join(" ", notes));
    }

    private static ReportLinkDto ToReportLink(LinksImagesLinkDto l) =>
        new(l.SourceUrl, l.TargetUrl, l.LinkType, l.HttpStatusCode, l.IsBroken, l.IsRedirect, l.FinalUrl);

    /// <summary>External links that answered 4xx/5xx (the audit checks a bounded number of external targets) and how many were never checked. Null when the lists cannot be read.</summary>
    private async Task<(int Broken, int NotChecked, List<ReportLinkDto> Rows)?> BrokenExternalAsync(Guid org, Guid web, Guid audit, int cap, CancellationToken ct)
    {
        try
        {
            var (clientErrors, clientTotal) = await CollectAsync(cap, (p, s) => _links.ListInternalLinksAsync(org, web, audit, new LinksImagesLinkFilter(null, "External", "4xx", null), p, s, ct));
            var (serverErrors, serverTotal) = await CollectAsync(cap, (p, s) => _links.ListInternalLinksAsync(org, web, audit, new LinksImagesLinkFilter(null, "External", "5xx", null), p, s, ct));
            var notChecked = await _links.ListInternalLinksAsync(org, web, audit, new LinksImagesLinkFilter(null, "External", "NotChecked", null), 1, 1, ct);
            var rows = clientErrors.Concat(serverErrors).Take(cap).Select(ToReportLink).ToList();
            return ((int)Math.Min(clientTotal + serverTotal, int.MaxValue), (int)Math.Min(notChecked.TotalCount, int.MaxValue), rows);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogInformation(ex, "Broken external links were not available for crawl job {CrawlJobId}", audit);
            return null;
        }
    }

    /// <summary>The pages of the orphan rule (LINK-003): the issue detail returns the first affected pages (a bounded list); null when the rule did not run.</summary>
    private async Task<List<ReportOrphanPageDto>?> OrphanPagesAsync(Guid org, Guid web, Guid audit, CancellationToken ct)
    {
        try
        {
            var issues = await _links.ListIssuesAsync(org, web, audit, new LinksImagesIssueFilter(null, "Link", null, null, null, "LINK-003"), 1, 10, ct);
            var orphan = issues.Items.FirstOrDefault(i => string.Equals(i.RuleCode, "LINK-003", StringComparison.OrdinalIgnoreCase));
            if (orphan is null) return new List<ReportOrphanPageDto>();
            var detail = await _links.GetIssueAsync(org, web, audit, orphan.Id, ct);
            return detail.AffectedPages.Select(p => new ReportOrphanPageDto(p.Url, p.Evidence)).ToList();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogInformation(ex, "Orphan pages were not available for crawl job {CrawlJobId}", audit);
            return null;
        }
    }

    private async Task<OnPageReportSectionDto> SitemapAsync(OnPageReportRow report, string key, string name, int cap, CancellationToken ct)
    {
        var (org, web, audit) = (report.OrganizationId, report.WebsiteId, report.CrawlJobId);
        var summary = await _sitemaps.GetSummaryAsync(org, web, audit, ct);
        if (NotEvaluated(summary.ProcessingStatus)) return Unavailable(key, name, "Sitemap analysis has not been completed for this audit.");

        var (files, fileTotal) = await CollectAsync(cap, (p, s) => _sitemaps.ListSitemapsAsync(org, web, audit, new SitemapListFilter(null, null, null, null, null, false), p, s, ct));
        var (issues, _) = await CollectAsync(cap, (p, s) => _sitemaps.ListIssuesAsync(org, web, audit, new SitemapIssueFilter(null, null, null, null, false), p, s, ct));
        var data = new ReportSitemapDto(summary.SitemapCount, summary.TotalSitemapUrls, summary.ErrorUrls,
            summary.SitemapCount > 0 ? "Discovered" : "NotDiscovered", summary.ComparisonState, summary.CrawlOnlyCount, summary.SitemapOnlyCount,
            files.Select(f => new ReportSitemapFileDto(f.SitemapUrl, f.SitemapType, f.UrlCount, f.ValidationStatus)).ToList(),
            issues.Select(i => new ReportIssueRowDto(i.RuleCode, i.RuleName, "Sitemap", i.Severity, i.AffectedUrls, i.SampleEvidence, i.Recommendation)).ToList());
        return Result(key, name, data.Sitemaps.Count, fileTotal, data);
    }

    /// <summary>Pages whose FCP, TTFB and Speed Index are read individually (one call per page); further pages keep those columns unavailable.</summary>
    private const int PerPageMetricPages = 100;

    private async Task<OnPageReportSectionDto> PerformanceAsync(OnPageReportRow report, OnPageReportStoredConfig config, string key, string name, int cap, CancellationToken ct)
    {
        var (org, web) = (report.OrganizationId, report.WebsiteId);
        // The performance audit id is not the crawl job id: pick the audit that was run for this crawl job.
        var audits = await _performance.ListAuditsAsync(org, web, ct);
        var audit = audits.Where(a => a.CrawlJobId == report.CrawlJobId).OrderByDescending(a => a.RequestedAt).FirstOrDefault();
        if (audit is null) return Unavailable(key, name, "No performance measurement was run for this audit.");

        var (pages, pageTotal) = await CollectAsync(cap, (p, s) => _performance.ListPagesAsync(org, web,
            new PerformancePageFilter(audit.Id, config.PageScope, null, null, null, null, null, config.DateFrom, config.DateTo, null, false), p, s, ct));

        // Metric summary (all devices) and the score trend of the website's audits.
        PerformanceOverviewDto? overview = null;
        try
        {
            overview = await _performance.GetOverviewAsync(org, web, audit.Id, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogInformation(ex, "Report {ReportId}: the performance overview was not available", report.Id);
        }

        // FCP / TTFB / Speed Index per page row, read from each page's latest metrics of this audit.
        var extra = new Dictionary<(Guid Page, string Device, string Type), Dictionary<string, decimal>>();
        var pageIds = pages.Select(p => p.PageId).Distinct().ToList();
        foreach (var pageId in pageIds.Take(PerPageMetricPages))
        {
            try
            {
                var detail = await _performance.GetPageAsync(org, web, pageId, audit.Id, ct);
                foreach (var m in detail.Metrics.Where(m => m.Available && m.Value is not null && m.MetricCode is "FCP" or "TTFB" or "SI"))
                {
                    var k = (pageId, m.Device.ToLowerInvariant(), m.MeasurementType.ToLowerInvariant());
                    if (!extra.TryGetValue(k, out var map)) extra[k] = map = new Dictionary<string, decimal>();
                    map[m.MetricCode] = m.Value!.Value;
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogInformation(ex, "Report {ReportId}: page metrics were not available for page {PageId}", report.Id, pageId);
            }
        }

        decimal? Pick(Guid pageId, string device, string type, string code) =>
            extra.TryGetValue((pageId, device.ToLowerInvariant(), type.ToLowerInvariant()), out var map) && map.TryGetValue(code, out var v) ? v : null;

        var rows = pages.Select(p => new ReportPerformancePageDto(p.PageUrl, p.Device, p.MeasurementType, p.Source, p.MeasuredAt, p.Score, p.Lcp, p.Inp, p.Cls,
            Pick(p.PageId, p.Device, p.MeasurementType, "FCP"), Pick(p.PageId, p.Device, p.MeasurementType, "TTFB"), Pick(p.PageId, p.Device, p.MeasurementType, "SI"))).ToList();

        var unavailable = new List<string>();
        if (rows.All(r => r.Fcp is null)) unavailable.Add("FCP");
        if (rows.All(r => r.Ttfb is null)) unavailable.Add("TTFB");
        if (rows.All(r => r.SpeedIndex is null)) unavailable.Add("SpeedIndex");

        var notes = new List<string>();
        if (pageIds.Count > PerPageMetricPages) notes.Add($"FCP, TTFB and Speed Index are shown for the first {PerPageMetricPages} pages only; other pages show them as unavailable, not zero.");
        else if (unavailable.Count > 0) notes.Add($"{string.Join(", ", unavailable)} {(unavailable.Count == 1 ? "was" : "were")} not returned by the provider and {(unavailable.Count == 1 ? "is" : "are")} shown as unavailable, not zero.");

        var data = new ReportPerformanceDto(audit.Provider, unavailable, rows, overview?.Metrics, overview?.Trend, overview?.AverageScoreMobile, overview?.AverageScoreDesktop);
        return Result(key, name, rows.Count, pageTotal, data, notes.Count == 0 ? null : string.Join(" ", notes));
    }

    /// <summary>
    /// DG-ON-014 F2.2 "Detailed Page Data": one row per audited page (status code and title from the audit snapshot) joined by URL with the metadata and content
    /// page facts of the same audit. A column whose analysis is not available stays null (never 0) and the dataset is flagged partial.
    /// </summary>
    private async Task<OnPageReportSectionDto> PageDataAsync(OnPageReportRow report, OnPageReportStoredConfig config, AuditSnapshotDetailDto snapshot, int cap, CancellationToken ct)
    {
        const string key = "pageData", name = "Page Data";
        var (org, web, audit) = (report.OrganizationId, report.WebsiteId, report.CrawlJobId);

        var (snapshotPages, total) = await CollectAsync(cap, (p, s) => _history.ListSnapshotPagesAsync(org, web, report.AuditSnapshotId, p, s, config.PageScope, ct));

        var notes = new List<string>();
        var metadata = new Dictionary<string, MetadataPageDto>(StringComparer.OrdinalIgnoreCase);
        var content = new Dictionary<string, ContentPageDto>(StringComparer.OrdinalIgnoreCase);

        if (await TryEvaluatedAsync(() => _metadata.GetSummaryAsync(org, web, audit, ct), s => s.Status, report.Id, "metadata"))
        {
            var (pages, _) = await CollectAsync(cap, (p, s) => _metadata.ListPagesAsync(org, web, audit, new MetadataPageFilter(config.PageScope, null, null, null, null), p, s, ct));
            foreach (var page in pages) metadata.TryAdd(page.Url, page);
        }
        else notes.Add("Metadata columns are unavailable for this audit.");

        if (await TryEvaluatedAsync(() => _content.GetSummaryAsync(org, web, audit, ct), s => s.Status, report.Id, "content"))
        {
            var (pages, _) = await CollectAsync(cap, (p, s) => _content.ListPagesAsync(org, web, audit, new ContentPageFilter(config.PageScope, null, null, null), p, s, ct));
            foreach (var page in pages) content.TryAdd(page.Url, page);
        }
        else notes.Add("Content columns are unavailable for this audit.");

        var rows = snapshotPages
            .Select(p =>
            {
                metadata.TryGetValue(p.Url, out var m);
                content.TryGetValue(p.Url, out var c);
                return new ReportPageDataRowDto(p.Url, p.StatusCode, p.Title ?? m?.Title, m?.CanonicalUrl, m?.Indexability, m?.WordCount ?? c?.WordCount, c?.QualityScore,
                    c?.PageType, m?.IssueCount, c?.IssueCount);
            })
            .OrderBy(r => r.PageUrl, StringComparer.Ordinal)
            .ToList();

        return Result(key, name, rows.Count, total, new ReportPageDataDto(rows), notes.Count == 0 ? null : string.Join(" ", notes));
    }

    private async Task<bool> TryEvaluatedAsync<T>(Func<Task<T>> read, Func<T, string?> status, Guid reportId, string what)
    {
        try
        {
            return !NotEvaluated(status(await read()));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Report {ReportId}: {What} analysis could not be read for the page data export", reportId, what);
            return false;
        }
    }
}
