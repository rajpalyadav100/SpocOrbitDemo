using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.AuditHistory;
using SpocOrbit.Platform.Application.Models.Content;
using SpocOrbit.Platform.Application.Models.Crawl;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Application.Seo.Content;
using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Domain.Exceptions;

namespace SpocOrbit.Platform.Application.Services;

/// <summary>
/// DG-ON-006: Content Quality and Page Relevance analysis. Every call first proves the website belongs to the organization and the audit (crawl job)
/// belongs to that website (otherwise 404). A run is queued (one active run per audit), executed by the worker from stored page facts only, persists
/// findings into <c>seo_findings</c> (deduplicated by fingerprint), per-page metrics into <c>seo_page_content_analysis</c> (unique per page and analysis
/// version) and an immutable per-run snapshot. All reads and the export use that snapshot, so totals, pages and issues always describe one audit.
/// </summary>
public sealed class ContentAnalysisService : IContentAnalysisService
{
    private const int ExportBatch = 500;
    private const int EvidenceItems = 10;
    private const int SampleChars = 300;
    private const int SnapshotEvidenceChars = 400;

    internal const string GuidanceNote =
        "Word-count thresholds are guidance per page type, not a ranking guarantee. Similarity results are candidates for review, not an automatic duplicate penalty.";

    private const string EvidenceNote = "Evidence is a candidate for review. Excerpts are short samples of the main content, not full pages.";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly IContentAnalysisRepository _repo;
    private readonly ICrawlRunRepository _runs;
    private readonly IWebsiteRepository _websites;
    private readonly ContentRuleEngine _engine;
    private readonly ContentAnalysisOptions _options;
    private readonly IClock _clock;
    private readonly ILogger<ContentAnalysisService> _logger;
    private readonly IIssueStatusService _issueStatus;
    private readonly IAuditIssueRunStatusRepository _runStatuses;

    public ContentAnalysisService(IContentAnalysisRepository repo, ICrawlRunRepository runs, IWebsiteRepository websites, ContentRuleEngine engine,
        ContentAnalysisOptions options, IClock clock, ILogger<ContentAnalysisService> logger, IIssueStatusService issueStatus,
        IAuditIssueRunStatusRepository runStatuses)
    {
        _issueStatus = issueStatus;
        _runStatuses = runStatuses;
        _repo = repo;
        _runs = runs;
        _websites = websites;
        _engine = engine;
        _options = options;
        _clock = clock;
        _logger = logger;
    }

    // ---- run ----

    public async Task<ContentRunResultDto> RunAsync(Guid organizationId, Guid websiteId, Guid auditId, CancellationToken ct = default)
    {
        var job = await EnsureAuditAsync(organizationId, websiteId, auditId, ct);
        if ((CrawlJobStatus)job.Status != CrawlJobStatus.Completed)
        {
            throw new ConflictException("Content analysis can only run for a completed audit.");
        }
        if (await _repo.CountPagesWithMainContentAsync(organizationId, websiteId, auditId, ct) == 0)
        {
            throw new ConflictException("This audit has no extracted main content. Run HTML extraction again before analyzing content.");
        }

        var (id, created) = await _repo.TryEnqueueAsync(organizationId, websiteId, auditId, _clock.UtcNow, ContentRuleCatalog.Version, ct);
        if (created)
        {
            _logger.LogInformation("Content analysis {RunId} queued for crawl job {CrawlJobId}", id, auditId);
            return new ContentRunResultDto(auditId, id, "Pending", "Content analysis queued.", false);
        }

        var active = await _repo.GetActiveAsync(organizationId, websiteId, auditId, ct);
        return new ContentRunResultDto(auditId, id, active?.Status ?? "Pending", "An analysis of this audit is already queued or running.", true);
    }

    public async Task<int> ProcessPendingAsync(TimeSpan lease, CancellationToken ct = default)
    {
        var now = _clock.UtcNow;
        var item = await _repo.ClaimNextAsync(now, now - lease, ct);
        if (item is null) return 0;

        await ExecuteAsync(item, ct);
        return 1;
    }

    private async Task ExecuteAsync(ContentWorkItem item, CancellationToken ct)
    {
        try
        {
            var rows = await _repo.LoadPagesAsync(item.OrganizationId, item.WebsiteId, item.CrawlJobId, _options.MaxPages + 1, true, ct);
            if (rows.Count > _options.MaxPages)
            {
                _logger.LogWarning("Content analysis {RunId} rejected: crawl job {CrawlJobId} has more than {MaxPages} pages", item.Id, item.CrawlJobId, _options.MaxPages);
                await _repo.FailAsync(item.Id, "TOO_MANY_PAGES", _clock.UtcNow, ct);
                return;
            }

            // A malformed page never aborts the run: it is dropped from analysis (counted as not analyzed) and logged.
            var pages = new List<ContentPage>(rows.Count);
            foreach (var row in rows)
            {
                try
                {
                    pages.Add(ContentPageFactory.Build(row));
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Content page {CrawlPageId} could not be read and is skipped", row.CrawlPageId);
                }
            }

            // No target-context source exists yet, so none is passed: CONTENT-004/005 report "unavailable" instead of unsupported findings.
            var audit = new ContentAuditContext(pages, _options, _clock.UtcNow);
            var outcomes = _engine.Evaluate(audit, ContentRuleCatalog.Definitions).ToList();

            var persisted = new List<ContentRuleOutcome>();
            foreach (var outcome in outcomes)
            {
                persisted.Add(outcome.Failed ? outcome : await PersistAsync(item, outcome, ct));
            }

            var ok = persisted.Where(o => !o.Failed).ToList();
            var failed = persisted.Where(o => o.Failed).Select(o => o.Rule.RuleCode).ToList();
            var results = BuildResults(audit, rows.Count - pages.Count, ok, failed);

            var metricsFailed = !await TryPersistPageMetricsAsync(item, audit, results, ct);
            if (metricsFailed) failed.Add("PAGE-METRICS");

            var issues = results.Rules.Sum(r => r.AffectedPages);
            await _repo.CompleteAsync(item.Id, failed.Count > 0 ? "CompletedWithErrors" : "Completed", results.Stats.PagesAnalyzed, issues,
                JsonSerializer.Serialize(results with { FailedRules = failed }, Json), _clock.UtcNow, ct);

            _logger.LogInformation(
                "Content analysis {RunId} for crawl job {CrawlJobId}: {Pages} page(s), {Issues} issue(s), {Failed} failed rule(s)",
                item.Id, item.CrawlJobId, results.Stats.PagesAnalyzed, issues, failed.Count);
        }
        catch (OperationCanceledException)
        {
            throw; // shutdown: the run stays Running and is re-claimed after its lease expires
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Content analysis {RunId} failed for crawl job {CrawlJobId}", item.Id, item.CrawlJobId);
            try
            {
                await _repo.FailAsync(item.Id, "ANALYSIS_FAILED", _clock.UtcNow, CancellationToken.None);
            }
            catch (Exception inner)
            {
                _logger.LogError(inner, "Could not mark content analysis {RunId} as failed", item.Id);
            }
        }
    }

    /// <summary>Writes one rule's findings. A persistence failure marks only that rule Failed, never the whole run.</summary>
    private async Task<ContentRuleOutcome> PersistAsync(ContentWorkItem item, ContentRuleOutcome outcome, CancellationToken ct)
    {
        var rule = outcome.Rule;
        try
        {
            foreach (var f in outcome.Findings)
            {
                await _repo.UpsertFindingAsync(item.OrganizationId, item.WebsiteId, item.CrawlJobId, rule.RuleCode, rule.RuleVersion, (int)SeoCategory.Content,
                    (int)rule.Severity, f.Url, f.Evidence, rule.RuleName, ContentRuleEngine.Fingerprint(rule.RuleCode, f.Url), ct);
            }
            return outcome;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Persisting findings of content rule {RuleCode} failed for crawl job {CrawlJobId}", rule.RuleCode, item.CrawlJobId);
            return outcome with { Failed = true };
        }
    }

    private async Task<bool> TryPersistPageMetricsAsync(ContentWorkItem item, ContentAuditContext audit, ContentEvaluationResults results, CancellationToken ct)
    {
        try
        {
            var entries = results.Pages.ToDictionary(e => e.Id);
            var exactIds = results.ExactGroups.SelectMany(g => g).Select(m => m.Id).ToHashSet();
            var rows = audit.Pages.Select(p =>
            {
                var analyzed = p.ContentAvailable;
                entries.TryGetValue(p.CrawlPageId, out var entry);
                var thin = analyzed ? (bool?)(audit.Options.For(p.PageType).ThinWords > 0 && p.WordCount < audit.Options.For(p.PageType).ThinWords) : null;
                return new ContentPageAnalysisRow(p.CrawlPageId, analyzed ? p.ContentHash : null, p.Language, analyzed ? p.WordCount : null,
                    analyzed ? p.CharacterCount : null, analyzed ? p.Paragraphs.Count : null, analyzed ? p.Headings.Count : null, thin,
                    analyzed ? exactIds.Contains(p.CrawlPageId) : (bool?)null, analyzed && exactIds.Contains(p.CrawlPageId) ? p.ContentHash : null,
                    p.ExtractionStatus == "Completed" ? 1 : p.ExtractionStatus == "Failed" ? 2 : p.ExtractionStatus == "Skipped" ? 3 : 0,
                    analyzed ? p.PageType : null, entry?.Group, analyzed ? entry?.Score : null);
            }).ToList();
            await _repo.UpsertPageAnalysesAsync(item.OrganizationId, item.WebsiteId, item.CrawlJobId, ContentRuleCatalog.Version, rows, _clock.UtcNow, ct);
            return true;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Persisting content page metrics failed for crawl job {CrawlJobId}", item.CrawlJobId);
            return false;
        }
    }

    private ContentEvaluationResults BuildResults(ContentAuditContext audit, int unreadablePages, IReadOnlyList<ContentRuleOutcome> ok, IReadOnlyList<string> failed)
    {
        var analyzed = audit.Analyzable;
        var rules = ok.Select(ToRuleResult).ToList();

        // Quality score: 100 minus a penalty per distinct rule hit (Error 40, Warning 20, Info 5), floored at 0.
        var penalty = new Dictionary<Guid, int>();
        var issueCount = new Dictionary<Guid, int>();
        foreach (var r in rules)
        {
            var cost = Enum.TryParse<SeoSeverity>(r.Severity, true, out var sev) ? sev switch { SeoSeverity.Error => 40, SeoSeverity.Warning => 20, _ => 5 } : 0;
            foreach (var a in r.Affected)
            {
                penalty[a.CrawlPageId] = penalty.GetValueOrDefault(a.CrawlPageId) + cost;
                issueCount[a.CrawlPageId] = issueCount.GetValueOrDefault(a.CrawlPageId) + 1;
            }
        }

        var groups = audit.Similarity.GroupIdByPage;
        var entries = analyzed.Select(p =>
        {
            var score = Math.Max(0, 100 - penalty.GetValueOrDefault(p.CrawlPageId));
            return new ContentPageEntry(p.CrawlPageId, p.PageType, p.WordCount, score, issueCount.GetValueOrDefault(p.CrawlPageId),
                groups.TryGetValue(p.CrawlPageId, out var g) ? g : null);
        }).ToList();

        var good = entries.Count(e => e.Score >= _options.GoodScore);
        var poor = entries.Count(e => e.Score < _options.PoorScore);
        var thin = rules.FirstOrDefault(r => r.RuleCode == "CONTENT-001")?.AffectedPages ?? 0;

        var stats = new ContentStats(analyzed.Count, audit.Pages.Count - analyzed.Count + unreadablePages,
            audit.Pages.Count(p => p.IsAnalyzable && !p.ContentAvailable), analyzed.Count(p => audit.Targets.ContainsKey(p.CrawlPageId)), thin, good,
            entries.Count - good - poor, poor, entries.Count == 0 ? null : Math.Round(entries.Average(e => e.Score), 1));

        var near = audit.Similarity.Pairs
            .Select(p => new ContentSimilarityDto(p.PrimaryPageId, p.PrimaryUrl, p.SimilarPageId, p.SimilarUrl, p.Score, "Near")).ToList();
        var exact = audit.Similarity.ExactGroups
            .Select(g => (IReadOnlyList<ContentGroupMember>)g.Select(p => new ContentGroupMember(p.CrawlPageId, p.Url)).ToList()).ToList();

        return new ContentEvaluationResults(stats, rules, entries, near, exact, failed, audit.RelevanceAvailable);
    }

    private static ContentRuleResult ToRuleResult(ContentRuleOutcome o)
    {
        var affected = o.Findings
            .GroupBy(f => f.CrawlPageId).Select(g => g.First())
            .Select(f => new ContentAffectedPage(f.CrawlPageId, f.Url, Truncate(f.Evidence, SnapshotEvidenceChars)!, Truncate(f.Actual, SnapshotEvidenceChars),
                Truncate(f.Expected, SnapshotEvidenceChars), f.Score, f.RelatedUrl, f.RelatedPageId))
            .ToList();
        var r = o.Rule;
        return new ContentRuleResult(r.RuleCode, r.RuleName, r.IssueKind, r.Category, r.Severity.ToString(), r.RuleVersion, r.Description, r.Recommendation,
            r.IsGuidance, affected.Count, affected);
    }

    private static string? Truncate(string? value, int max) => value is not null && value.Length > max ? value[..max] : value;

    // ---- reads ----

    public async Task<ContentSummaryDto> GetSummaryAsync(Guid organizationId, Guid websiteId, Guid auditId, CancellationToken ct = default)
    {
        await EnsureAuditAsync(organizationId, websiteId, auditId, ct);
        var snap = await LoadSnapshotAsync(organizationId, websiteId, auditId, ct);
        if (snap is null)
        {
            var active = await _repo.GetActiveAsync(organizationId, websiteId, auditId, ct);
            return new ContentSummaryDto(websiteId, auditId, active?.Status ?? "NotEvaluated", null, null, 0, 0, 0, 0, 0, 0, 0, null, "Unavailable",
                Array.Empty<ContentIssueTypeCountDto>(), Array.Empty<ContentCategoryCountDto>(), new ContentDistributionDto(0, 0, 0, 0, 0, 0),
                new ContentInsightsDto(0, 0, 0, 0, 0), new Dictionary<string, int>(), new Dictionary<string, int>(), null, GuidanceNote,
                new ContentKpisDto(Kpi(0, null, null), Kpi(0, null, null), Kpi(0, null, null), Kpi(0, null, null), Kpi(0, null, null), Kpi(0, null, null)),
                Array.Empty<ContentCategoryLabelDto>(), Array.Empty<ContentDistributionItemDto>(), Array.Empty<ContentInsightDto>(),
                ContentRuleCatalog.Definitions.Select(d => new ContentRuleRefDto(d.RuleCode, d.RuleName)).ToList(), new ContentTabCountsDto(0, 0, 0, 0));
        }

        var (row, results) = snap.Value;
        var s = results.Stats;
        var total = s.PagesAnalyzed;
        var statuses = await StatusViewAsync(organizationId, websiteId, auditId, ct);
        var issues = results.Rules.Where(r => r.AffectedPages > 0).ToList();

        var byType = results.Rules.Select(r => new ContentIssueTypeCountDto(r.RuleCode, r.RuleName, r.Category, r.AffectedPages)).Where(t => t.Count > 0).ToList();
        var byCategory = issues.GroupBy(r => r.Category).Select(g => new ContentCategoryCountDto(g.Key, g.Sum(r => r.AffectedPages)))
            .OrderByDescending(c => c.Count).ThenBy(c => c.Category, StringComparer.Ordinal).ToList();
        var bySeverity = issues.GroupBy(r => r.Severity).ToDictionary(g => g.Key, g => g.Sum(r => r.AffectedPages));
        var byStatus = issues.GroupBy(r => statuses.For(r.RuleCode, r.AffectedPages)).ToDictionary(g => g.Key, g => g.Sum(r => r.AffectedPages));

        var sufficient = Math.Max(0, total - s.ThinPages);
        var candidates = results.NearPairs.Count + results.ExactGroups.Sum(g => g.Count - 1);

        var previous = (await _repo.ListLatestPerAuditAsync(organizationId, websiteId, 6, ct))
            .FirstOrDefault(e => e.CrawlJobId != auditId && e.CompletedAt is not null && row.CompletedAt is not null && e.CompletedAt < row.CompletedAt);

        var changes = Changes(row, previous, s);
        double? Change(string key) => changes is not null && changes.TryGetValue(key, out var v) ? v : null;

        var kpis = new ContentKpisDto(
            Kpi(total, null, Change("pagesAnalyzed")),
            Kpi(total, Pct(total, total), null),
            Kpi(candidates, Pct(candidates, total), null),
            Kpi(s.ThinPages, Pct(s.ThinPages, total), Change("thinContentPages")),
            Kpi(s.PagesWithTargetContext, Pct(s.PagesWithTargetContext, total), null),
            Kpi(s.AverageScore ?? 0, s.AverageScore, null));

        var categories = byCategory.Select(c => new ContentCategoryLabelDto(c.Category, c.Category, c.Count)).ToList();
        var distribution = new[]
        {
            new ContentDistributionItemDto("Good", s.Good, Pct(s.Good, total)),
            new ContentDistributionItemDto("NeedsImprovement", s.NeedsImprovement, Pct(s.NeedsImprovement, total)),
            new ContentDistributionItemDto("Poor", s.Poor, Pct(s.Poor, total))
        };

        var insights = new List<ContentInsightDto>
        {
            new(Pct(sufficient, total) >= 90 ? "success" : "warning", $"{Pct(sufficient, total):0.#}% of pages have sufficient main content"),
            new(Pct(s.Good, total) >= 80 ? "success" : "warning", $"{Pct(s.Good, total):0.#}% of pages meet the content quality criteria")
        };
        if (candidates > 0) insights.Add(new ContentInsightDto("warning", $"{candidates} page(s) are similarity candidates to review (not a confirmed duplicate penalty)"));
        if (s.ThinPages > 0) insights.Add(new ContentInsightDto("warning", $"{s.ThinPages} page(s) have thin content for their page type"));
        insights.Add(results.RelevanceAvailable
            ? new ContentInsightDto("info", $"{Pct(s.PagesWithTargetContext, total):0.#}% of pages have a mapped target context")
            : new ContentInsightDto("info", "Relevance analysis is unavailable: no target context is mapped"));
        if (s.PagesAwaitingReextraction > 0)
            insights.Add(new ContentInsightDto("info", $"{s.PagesAwaitingReextraction} page(s) need re-extraction before their content can be analyzed"));

        var recommendations = results.Rules.Count(r => r.AffectedPages > 0);
        var tabCounts = new ContentTabCountsDto(issues.Count, total, candidates, recommendations);
        var ruleRefs = ContentRuleCatalog.Definitions.Select(d => new ContentRuleRefDto(d.RuleCode, d.RuleName)).ToList();

        return new ContentSummaryDto(websiteId, auditId, row.Status, row.CompletedAt, row.RuleSetVersion, total, s.PagesNotAnalyzed, s.PagesAwaitingReextraction,
            total, candidates, s.ThinPages, s.PagesWithTargetContext, s.AverageScore, results.RelevanceAvailable ? "Available" : "Unavailable", byType, byCategory,
            new ContentDistributionDto(s.Good, s.NeedsImprovement, s.Poor, Pct(s.Good, total), Pct(s.NeedsImprovement, total), Pct(s.Poor, total)),
            new ContentInsightsDto(Pct(sufficient, total), Pct(s.Good, total), candidates, s.ThinPages, Pct(s.PagesWithTargetContext, total)),
            bySeverity, byStatus, changes, GuidanceNote, kpis, categories, distribution, insights, ruleRefs, tabCounts);
    }

    private static ContentKpiDto Kpi(double value, double? percent, double? change) => new(value, percent, change);

    public async Task<PagedResult<ContentPageDto>> ListPagesAsync(Guid organizationId, Guid websiteId, Guid auditId, ContentPageFilter filter, int page,
        int pageSize, CancellationToken ct = default)
    {
        await EnsureAuditAsync(organizationId, websiteId, auditId, ct);
        var req = new PageRequest { Page = page, PageSize = pageSize };
        var snap = await LoadSnapshotAsync(organizationId, websiteId, auditId, ct);
        if (snap is null) return new PagedResult<ContentPageDto>(Array.Empty<ContentPageDto>(), req.Page, req.PageSize, 0);

        var entries = snap.Value.Results.Pages.GroupBy(e => e.Id).ToDictionary(g => g.Key, g => g.First());
        var rows = await _repo.LoadPagesAsync(organizationId, websiteId, auditId, _options.MaxPages, false, ct);

        var items = rows.Select(r => ToPageDto(r, entries)).Where(d => MatchesPage(filter, d));
        var desc = filter.Descending;
        var ordered = filter.SortBy?.ToLowerInvariant() switch
        {
            "title" => Order(items, d => d.Title ?? string.Empty, desc, StringComparer.OrdinalIgnoreCase),
            "pagetype" => Order(items, d => d.PageType, desc, StringComparer.OrdinalIgnoreCase),
            "wordcount" => Order(items, d => d.WordCount ?? -1, desc),
            "score" => Order(items, d => d.QualityScore ?? -1, desc),
            "issues" => Order(items, d => d.IssueCount, desc),
            "lastcrawled" => Order(items, d => d.LastCrawledAt ?? DateTimeOffset.MinValue, desc),
            "status" => Order(items, d => d.Status, desc, StringComparer.OrdinalIgnoreCase),
            _ => Order(items, d => d.Url, desc, StringComparer.Ordinal)
        };
        var all = ordered.ThenBy(d => d.Url, StringComparer.Ordinal).ThenBy(d => d.CrawlPageId).ToList();
        return new PagedResult<ContentPageDto>(all.Skip(req.Offset).Take(req.PageSize).ToList(), req.Page, req.PageSize, all.Count);
    }

    public async Task<PagedResult<ContentSimilarityDto>> ListSimilarityAsync(Guid organizationId, Guid websiteId, Guid auditId, ContentSimilarityFilter filter,
        int page, int pageSize, CancellationToken ct = default)
    {
        await EnsureAuditAsync(organizationId, websiteId, auditId, ct);
        var req = new PageRequest { Page = page, PageSize = pageSize };
        var snap = await LoadSnapshotAsync(organizationId, websiteId, auditId, ct);
        if (snap is null) return new PagedResult<ContentSimilarityDto>(Array.Empty<ContentSimilarityDto>(), req.Page, req.PageSize, 0);

        // Identical groups are exposed as pairs of the group's first page against each other member (score 1.0), then the near-duplicate candidates.
        var identical = snap.Value.Results.ExactGroups.SelectMany(g => g.Skip(1)
            .Select(m => new ContentSimilarityDto(g[0].Id, g[0].Url, m.Id, m.Url, 1.0, "Identical")));
        var q = identical.Concat(snap.Value.Results.NearPairs).AsEnumerable();
        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var s = filter.Search.Trim();
            q = q.Where(p => p.PrimaryUrl.Contains(s, StringComparison.OrdinalIgnoreCase) || p.SimilarUrl.Contains(s, StringComparison.OrdinalIgnoreCase));
        }
        if (filter.MinScore is { } min) q = q.Where(p => p.Score >= min);
        if (!IsAll(filter.Kind)) q = q.Where(p => string.Equals(p.Kind, filter.Kind, StringComparison.OrdinalIgnoreCase));

        var all = q.OrderByDescending(p => p.Score).ThenBy(p => p.PrimaryUrl, StringComparer.Ordinal).ThenBy(p => p.SimilarUrl, StringComparer.Ordinal).ToList();
        return new PagedResult<ContentSimilarityDto>(all.Skip(req.Offset).Take(req.PageSize).ToList(), req.Page, req.PageSize, all.Count);
    }

    public async Task<PagedResult<ContentIssueDto>> ListIssuesAsync(Guid organizationId, Guid websiteId, Guid auditId, ContentIssueFilter filter, int page,
        int pageSize, CancellationToken ct = default)
    {
        await EnsureAuditAsync(organizationId, websiteId, auditId, ct);
        var req = new PageRequest { Page = page, PageSize = pageSize };
        var snap = await LoadSnapshotAsync(organizationId, websiteId, auditId, ct);
        if (snap is null) return new PagedResult<ContentIssueDto>(Array.Empty<ContentIssueDto>(), req.Page, req.PageSize, 0);

        var all = FilterAndSortIssues(await BuildIssuesAsync(organizationId, websiteId, auditId, snap.Value, ct), filter);
        return new PagedResult<ContentIssueDto>(all.Skip(req.Offset).Take(req.PageSize).ToList(), req.Page, req.PageSize, all.Count);
    }

    public async Task<ContentIssueDetailDto> GetIssueAsync(Guid organizationId, Guid websiteId, Guid auditId, Guid issueId, CancellationToken ct = default)
    {
        await EnsureAuditAsync(organizationId, websiteId, auditId, ct);
        var (row, results, rule) = await FindIssueAsync(organizationId, websiteId, auditId, issueId, ct);

        var dates = (await _repo.ListFindingDatesAsync(organizationId, websiteId, ct)).FirstOrDefault(d => d.RuleCode == rule.RuleCode);
        var statuses = await StatusViewAsync(organizationId, websiteId, auditId, ct);
        var issue = ToIssue(rule, auditId, results.Stats.PagesAnalyzed, row, dates, statuses);

        var first = rule.Affected.FirstOrDefault();
        var example = first is null ? null : new ContentExampleDto(first.CrawlPageId, first.Url, first.Evidence, first.Actual, first.Expected, first.Score, first.RelatedUrl);

        return new ContentIssueDetailDto(issue, auditId, rule.RuleVersion, rule.Description, example, ToRecommendation(rule), await BuildHistoryAsync(organizationId, websiteId, rule.RuleCode, ct));
    }

    public async Task<PagedResult<ContentAffectedPageDto>> ListIssuePagesAsync(Guid organizationId, Guid websiteId, Guid auditId, Guid issueId, string? search,
        int page, int pageSize, CancellationToken ct = default)
    {
        await EnsureAuditAsync(organizationId, websiteId, auditId, ct);
        var (_, results, rule) = await FindIssueAsync(organizationId, websiteId, auditId, issueId, ct);
        var req = new PageRequest { Page = page, PageSize = pageSize };
        var entries = results.Pages.GroupBy(e => e.Id).ToDictionary(g => g.Key, g => g.First());

        var filtered = rule.Affected
            .Where(a => string.IsNullOrWhiteSpace(search)
                        || a.Url.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase)
                        || a.Evidence.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase))
            .OrderBy(a => a.Url, StringComparer.Ordinal).ThenBy(a => a.CrawlPageId)
            .ToList();

        var slice = filtered.Skip(req.Offset).Take(req.PageSize).ToList();
        var rows = slice.Count == 0
            ? new Dictionary<Guid, ContentPageRow>()
            : (await _repo.LoadPagesByIdsAsync(organizationId, websiteId, auditId, slice.Select(a => a.CrawlPageId).ToList(), false, ct))
                .GroupBy(r => r.CrawlPageId).ToDictionary(g => g.Key, g => g.First());

        var items = slice.Select(a =>
        {
            rows.TryGetValue(a.CrawlPageId, out var r);
            entries.TryGetValue(a.CrawlPageId, out var e);
            return new ContentAffectedPageDto(a.CrawlPageId, a.Url, r?.PageTitle, e?.Type ?? ContentPageTypes.General, e?.Words, r?.FetchedAt, a.Evidence, a.Actual,
                a.Expected, a.Score, a.RelatedUrl);
        }).ToList();
        return new PagedResult<ContentAffectedPageDto>(items, req.Page, req.PageSize, filtered.Count);
    }

    public async Task<ContentEvidenceDto> GetIssueEvidenceAsync(Guid organizationId, Guid websiteId, Guid auditId, Guid issueId, CancellationToken ct = default)
    {
        await EnsureAuditAsync(organizationId, websiteId, auditId, ct);
        var (_, _, rule) = await FindIssueAsync(organizationId, websiteId, auditId, issueId, ct);
        var top = rule.Affected.OrderByDescending(a => a.Score ?? 0).ThenBy(a => a.Url, StringComparer.Ordinal).Take(EvidenceItems).ToList();

        // Excerpts are only built for similarity evidence (a related page exists); main text is read for these few pages and never returned whole.
        var ids = top.Where(a => a.RelatedPageId is not null).SelectMany(a => new[] { a.CrawlPageId, a.RelatedPageId!.Value }).Distinct().ToList();
        var texts = ids.Count == 0
            ? new Dictionary<Guid, ContentPage>()
            : (await _repo.LoadPagesByIdsAsync(organizationId, websiteId, auditId, ids, true, ct))
                .GroupBy(r => r.CrawlPageId).ToDictionary(g => g.Key, g => ContentPageFactory.Build(g.First()));

        var items = top.Select(a =>
        {
            string? primary = null, related = null;
            if (a.RelatedPageId is { } rid && texts.TryGetValue(a.CrawlPageId, out var p) && texts.TryGetValue(rid, out var r))
            {
                (primary, related) = Excerpts(p, r);
            }
            return new ContentEvidenceItemDto(a.CrawlPageId, a.Url, a.Evidence, a.Actual, a.Expected, a.Score, a.RelatedUrl, primary, related);
        }).ToList();

        return new ContentEvidenceDto(issueId, rule.RuleCode, EvidenceNote, items);
    }

    public async Task<IReadOnlyList<ContentIssueHistoryDto>> ListIssueHistoryAsync(Guid organizationId, Guid websiteId, Guid auditId, Guid issueId,
        CancellationToken ct = default)
    {
        await EnsureAuditAsync(organizationId, websiteId, auditId, ct);
        var (_, _, rule) = await FindIssueAsync(organizationId, websiteId, auditId, issueId, ct);
        return await BuildHistoryAsync(organizationId, websiteId, rule.RuleCode, ct);
    }

    // ---- status ----

    public async Task<ContentStatusUpdateDto> UpdateIssueStatusAsync(Guid organizationId, Guid userId, Guid websiteId, Guid auditId, Guid issueId, string status,
        CancellationToken ct = default)
    {
        await EnsureAuditAsync(organizationId, websiteId, auditId, ct);

        // GAP-18 / GAP-34: the unified status applies to the rule's findings across the website (rule-wide scope kept on purpose); IgnoredThisRun is
        // the GAP-10 overlay for this audit only. Same flow as Metadata, Technical SEO and Sitemaps (OnPageRuleStatus).
        var name = OnPageRuleStatus.Normalize(status);
        var (_, _, rule) = await FindIssueAsync(organizationId, websiteId, auditId, issueId, ct);
        if (rule.AffectedPages == 0) throw new ConflictException("This issue affects no page in this audit, so there is nothing to update.");

        var view = await StatusViewAsync(organizationId, websiteId, auditId, ct);
        var changed = await OnPageRuleStatus.ApplyAsync(_issueStatus, _runStatuses, view, organizationId, userId, websiteId, auditId,
            AuditIssueModules.ContentAnalysis, rule.RuleCode, name, ct);

        // Structured, PII-free audit trail of the change (the actor is the authenticated caller of this organization's request).
        _logger.LogInformation("Content issue {RuleCode} set to {Status} for website {WebsiteId} audit {AuditId} ({Findings} finding(s)) in organization {OrganizationId}",
            rule.RuleCode, name, websiteId, auditId, changed, organizationId);
        return new ContentStatusUpdateDto(issueId, rule.RuleCode, name, changed);
    }

    // ---- export ----

    public async Task<ContentExportDto> PrepareExportAsync(Guid organizationId, Guid websiteId, Guid auditId, string scope, ContentPageFilter pageFilter,
        ContentIssueFilter issueFilter, CancellationToken ct = default)
    {
        await EnsureAuditAsync(organizationId, websiteId, auditId, ct);
        var snap = await LoadSnapshotAsync(organizationId, websiteId, auditId, ct)
                   ?? throw new ConflictException("Run a content analysis for this audit before exporting.");

        var stamp = (snap.Row.CompletedAt ?? _clock.UtcNow).ToString("yyyyMMdd", CultureInfo.InvariantCulture);
        if (string.Equals(scope, ContentExportScopes.Issues, StringComparison.OrdinalIgnoreCase))
        {
            var issues = FilterAndSortIssues(await BuildIssuesAsync(organizationId, websiteId, auditId, snap, ct), issueFilter);
            return new ContentExportDto($"content-issues-{stamp}.csv", async (stream, token) =>
            {
                await using var w = new StreamWriter(stream, new UTF8Encoding(false), 4096, leaveOpen: true);
                await w.WriteLineAsync("Rule Code,Rule Name,Category,Severity,Affected Pages,Affected %,Status,First Detected,Last Detected,Recommendation");
                foreach (var i in issues)
                {
                    token.ThrowIfCancellationRequested();
                    await w.WriteLineAsync(string.Join(',', Cell(i.RuleCode), Cell(i.RuleName), Cell(i.Category), Cell(i.Severity),
                        i.AffectedPages.ToString(CultureInfo.InvariantCulture), i.AffectedPercentage.ToString("0.0", CultureInfo.InvariantCulture), Cell(i.Status),
                        Cell(i.FirstDetectedAt?.ToString("O")), Cell(i.LastDetectedAt?.ToString("O")), Cell(i.Recommendation)));
                }
                await w.FlushAsync(token);
            });
        }

        if (!string.Equals(scope, ContentExportScopes.Pages, StringComparison.OrdinalIgnoreCase))
        {
            throw Invalid("scope", "Scope must be pages or issues.");
        }

        var entries = snap.Results.Pages.GroupBy(e => e.Id).ToDictionary(g => g.Key, g => g.First());
        return new ContentExportDto($"content-pages-{stamp}.csv", async (stream, token) =>
        {
            await using var w = new StreamWriter(stream, new UTF8Encoding(false), 4096, leaveOpen: true);
            await w.WriteLineAsync("Page URL,Title,Page Type,Word Count,Quality Score,Issues,Last Crawled,Status,Language");

            // Keyset batches (ordered by URL): the audit is never held in memory.
            string? afterUrl = null;
            Guid? afterId = null;
            while (true)
            {
                token.ThrowIfCancellationRequested();
                var batch = await _repo.LoadPageBatchAsync(organizationId, websiteId, auditId, afterUrl, afterId, ExportBatch, token);
                foreach (var r in batch)
                {
                    var d = ToPageDto(r, entries);
                    if (!MatchesPage(pageFilter, d)) continue;
                    await w.WriteLineAsync(string.Join(',', Cell(d.Url), Cell(d.Title), Cell(d.PageType), d.WordCount?.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
                        d.QualityScore?.ToString("0.#", CultureInfo.InvariantCulture) ?? string.Empty, d.IssueCount.ToString(CultureInfo.InvariantCulture),
                        Cell(d.LastCrawledAt?.ToString("O")), Cell(d.Status), Cell(d.Language)));
                }
                await w.FlushAsync(token);
                if (batch.Count < ExportBatch) break;
                afterUrl = batch[^1].Url;
                afterId = batch[^1].CrawlPageId;
            }
        });
    }

    /// <summary>Text cells starting with = + - @ (or control characters) are prefixed so a spreadsheet never evaluates them as a formula.</summary>
    private static string Cell(string? value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;
        var s = "=+-@\t\r".IndexOf(value[0]) >= 0 ? "'" + value : value;
        return s.IndexOfAny(new[] { ',', '"', '\n', '\r' }) >= 0 ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
    }

    // ---- helpers ----

    private static ContentPageDto ToPageDto(ContentPageRow r, IReadOnlyDictionary<Guid, ContentPageEntry> entries)
    {
        entries.TryGetValue(r.CrawlPageId, out var e);
        var status = e is not null ? "Analyzed" : r.ExtractionStatus switch
        {
            (int)ExtractionStatus.Completed => "NotAnalyzed",
            (int)ExtractionStatus.Failed => "Failed",
            (int)ExtractionStatus.Skipped => "Skipped",
            (int)ExtractionStatus.Pending => "Pending",
            _ => "NotExtracted"
        };
        return new ContentPageDto(r.CrawlPageId, r.Url, e is null ? null : r.PageTitle, e?.Type ?? ContentPageTypes.General, e?.Words, e?.Score, e?.Issues ?? 0, status,
            r.FetchedAt, e is null ? null : r.Language, e?.Group);
    }

    private static bool MatchesPage(ContentPageFilter f, ContentPageDto d)
    {
        if (!string.IsNullOrWhiteSpace(f.Search))
        {
            var q = f.Search.Trim();
            if (!d.Url.Contains(q, StringComparison.OrdinalIgnoreCase) && !(d.Title?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false)) return false;
        }
        if (!IsAll(f.Status) && !string.Equals(d.Status, f.Status, StringComparison.OrdinalIgnoreCase)) return false;
        if (!IsAll(f.PageType) && !string.Equals(d.PageType, f.PageType, StringComparison.OrdinalIgnoreCase)) return false;
        return f.IssueState?.Trim().ToLowerInvariant() switch
        {
            "withissues" => d.IssueCount > 0,
            "none" => d.IssueCount == 0,
            _ => true
        };
    }

    private static IOrderedEnumerable<T> Order<T, TKey>(IEnumerable<T> source, Func<T, TKey> key, bool desc, IComparer<TKey>? comparer = null) =>
        desc ? source.OrderByDescending(key, comparer) : source.OrderBy(key, comparer);

    /// <summary>GAP-34: the website-wide rule statuses and this audit's IgnoredThisRun overlays. <see cref="RuleStatusView.For"/> gives Resolved when no
    /// page is affected, then website Ignored, this audit's overlay, the GAP-18 unified status (InReview, Accepted, Fixed), otherwise Open.</summary>
    private async Task<RuleStatusView> StatusViewAsync(Guid organizationId, Guid websiteId, Guid auditId, CancellationToken ct) =>
        await OnPageRuleStatus.LoadAsync(await _repo.ListRuleStatusesAsync(organizationId, websiteId, ct), _runStatuses, organizationId, websiteId, auditId,
            AuditIssueModules.ContentAnalysis, ct);

    private async Task<IReadOnlyList<ContentIssueDto>> BuildIssuesAsync(Guid organizationId, Guid websiteId, Guid auditId,
        (ContentRunRow Row, ContentEvaluationResults Results) snap, CancellationToken ct)
    {
        var dates = (await _repo.ListFindingDatesAsync(organizationId, websiteId, ct)).GroupBy(d => d.RuleCode).ToDictionary(g => g.Key, g => g.First());
        var statuses = await StatusViewAsync(organizationId, websiteId, auditId, ct);
        return snap.Results.Rules
            .Select(r => ToIssue(r, auditId, snap.Results.Stats.PagesAnalyzed, snap.Row, dates.GetValueOrDefault(r.RuleCode), statuses))
            .ToList();
    }

    private static ContentIssueDto ToIssue(ContentRuleResult r, Guid auditId, int pagesAnalyzed, ContentRunRow row, ContentFindingDateRow? dates,
        RuleStatusView statuses)
    {
        var first = r.Affected.FirstOrDefault();
        var sample = first is null ? null : $"{r.AffectedPages} page(s), e.g. {first.Url}: {first.Evidence}";
        var firstDetected = dates is null ? row.CompletedAt : (row.CompletedAt is { } c && c < dates.FirstSeenAt ? c : dates.FirstSeenAt);
        return new ContentIssueDto(StableId(auditId, r.RuleCode), r.RuleCode, r.RuleName, r.IssueKind, r.Category, r.Severity, r.AffectedPages,
            Pct(r.AffectedPages, pagesAnalyzed), statuses.For(r.RuleCode, r.AffectedPages), sample, r.Recommendation, r.IsGuidance, firstDetected, row.CompletedAt);
    }

    private static IReadOnlyList<ContentIssueDto> FilterAndSortIssues(IReadOnlyList<ContentIssueDto> issues, ContentIssueFilter f)
    {
        var q = issues.AsEnumerable();
        if (!string.IsNullOrWhiteSpace(f.Search))
        {
            var s = f.Search.Trim();
            q = q.Where(i => i.RuleCode.Contains(s, StringComparison.OrdinalIgnoreCase) || i.RuleName.Contains(s, StringComparison.OrdinalIgnoreCase)
                             || (i.SampleEvidence?.Contains(s, StringComparison.OrdinalIgnoreCase) ?? false));
        }
        if (!IsAll(f.Severity)) q = q.Where(i => string.Equals(i.Severity, f.Severity, StringComparison.OrdinalIgnoreCase));
        if (!IsAll(f.Status)) q = q.Where(i => string.Equals(i.Status, f.Status, StringComparison.OrdinalIgnoreCase));
        if (!IsAll(f.Category)) q = q.Where(i => string.Equals(i.Category, f.Category, StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(f.RuleCode)) q = q.Where(i => string.Equals(i.RuleCode, f.RuleCode.Trim(), StringComparison.OrdinalIgnoreCase));

        var desc = f.Descending;
        var ordered = f.SortBy?.ToLowerInvariant() switch
        {
            "rulecode" => Order(q, i => i.RuleCode, desc, StringComparer.Ordinal),
            "category" => Order(q, i => i.Category, desc, StringComparer.OrdinalIgnoreCase),
            "status" => Order(q, i => i.Status, desc, StringComparer.OrdinalIgnoreCase),
            "affectedpages" => Order(q, i => i.AffectedPages, desc),
            "severity" => Order(q, i => SeverityRank(i.Severity), desc),
            _ => q.OrderByDescending(i => SeverityRank(i.Severity)).ThenByDescending(i => i.AffectedPages)
        };
        return ordered.ThenBy(i => i.RuleCode, StringComparer.Ordinal).ToList();
    }

    private async Task<(ContentRunRow Row, ContentEvaluationResults Results, ContentRuleResult Rule)> FindIssueAsync(Guid organizationId, Guid websiteId,
        Guid auditId, Guid issueId, CancellationToken ct)
    {
        var snap = await LoadSnapshotAsync(organizationId, websiteId, auditId, ct) ?? throw new NotFoundException("Content issue", issueId);
        var rule = snap.Results.Rules.FirstOrDefault(r => StableId(auditId, r.RuleCode) == issueId) ?? throw new NotFoundException("Content issue", issueId);
        return (snap.Row, snap.Results, rule);
    }

    private async Task<IReadOnlyList<ContentIssueHistoryDto>> BuildHistoryAsync(Guid organizationId, Guid websiteId, string ruleCode, CancellationToken ct)
    {
        var history = new List<ContentIssueHistoryDto>();
        foreach (var e in await _repo.ListLatestPerAuditAsync(organizationId, websiteId, 6, ct))
        {
            var r = ParseResults(e).Rules.FirstOrDefault(x => x.RuleCode == ruleCode);
            if (r is null || e.CompletedAt is null) continue;
            history.Add(new ContentIssueHistoryDto(e.CrawlJobId, e.CompletedAt.Value, r.AffectedPages, r.AffectedPages == 0 ? ContentIssueStatuses.Resolved : ContentIssueStatuses.Open));
        }
        return history.OrderByDescending(h => h.EvaluatedAt).ToList();
    }

    private static ContentRecommendationDto ToRecommendation(ContentRuleResult r) =>
        new(r.RuleCode, r.RuleName, r.Severity, r.AffectedPages, r.Recommendation,
            r.AffectedPages == 0 ? "No action needed." : $"Review {r.AffectedPages} affected page(s): {r.Recommendation}");

    /// <summary>Short matching excerpts: the longest paragraph of the primary page and the most similar paragraph of the related page.</summary>
    private static (string? Primary, string? Related) Excerpts(ContentPage primary, ContentPage related)
    {
        var a = primary.Paragraphs.OrderByDescending(p => p.Length).FirstOrDefault();
        if (a is null) return (null, null);
        var tokensA = ContentText.Tokens(a).ToHashSet(StringComparer.Ordinal);
        var best = related.Paragraphs
            .Select(p => (Text: p, Score: Overlap(tokensA, ContentText.Tokens(p))))
            .OrderByDescending(x => x.Score).FirstOrDefault();
        return (Truncate(a, SampleChars), best.Text is null ? null : Truncate(best.Text, SampleChars));
    }

    private static double Overlap(HashSet<string> a, IReadOnlyList<string> b)
    {
        if (a.Count == 0 || b.Count == 0) return 0;
        var inter = b.Distinct().Count(a.Contains);
        return (double)inter / (a.Count + b.Distinct().Count() - inter);
    }

    private async Task<(ContentRunRow Row, ContentEvaluationResults Results)?> LoadSnapshotAsync(Guid organizationId, Guid websiteId, Guid auditId, CancellationToken ct)
    {
        var row = await _repo.GetLatestCompletedAsync(organizationId, websiteId, auditId, ct);
        return row is null ? null : (row, ParseResults(row));
    }

    private static ContentEvaluationResults ParseResults(ContentRunRow e)
    {
        var empty = new ContentEvaluationResults(new ContentStats(0, 0, 0, 0, 0, 0, 0, 0, null), Array.Empty<ContentRuleResult>(), Array.Empty<ContentPageEntry>(),
            Array.Empty<ContentSimilarityDto>(), Array.Empty<IReadOnlyList<ContentGroupMember>>(), Array.Empty<string>(), false);
        if (string.IsNullOrWhiteSpace(e.ResultsJson)) return empty;
        try
        {
            return JsonSerializer.Deserialize<ContentEvaluationResults>(e.ResultsJson, Json) ?? empty;
        }
        catch (JsonException)
        {
            return empty;
        }
    }

    /// <summary>Percentage change versus the previous analyzed audit; a metric with a zero previous value is omitted.</summary>
    private static IReadOnlyDictionary<string, double>? Changes(ContentRunRow cur, ContentRunRow? prev, ContentStats stats)
    {
        if (prev is null) return null;
        var map = new Dictionary<string, double>();
        void Add(string key, int now, int before)
        {
            if (before != 0) map[key] = Math.Round(100.0 * (now - before) / before, 1);
        }
        var previous = ParseResults(prev);
        Add("pagesAnalyzed", cur.PagesAnalyzed, prev.PagesAnalyzed);
        Add("issues", cur.IssueCount, prev.IssueCount);
        Add("thinContentPages", stats.ThinPages, previous.Stats.ThinPages);
        return map.Count == 0 ? null : map;
    }

    private static double Pct(int part, int total) => total == 0 ? 0 : Math.Round(100.0 * part / total, 1);

    private static bool IsAll(string? v) => string.IsNullOrWhiteSpace(v) || v.Equals("All", StringComparison.OrdinalIgnoreCase);

    private static int SeverityRank(string severity) => Enum.TryParse<SeoSeverity>(severity, true, out var s) ? (int)s : -1;

    /// <summary>Stable per audit and rule, so an issue link survives a rerun of the same audit.</summary>
    internal static Guid StableId(Guid auditId, string ruleCode) =>
        new(MD5.HashData(Encoding.UTF8.GetBytes($"content|{auditId:N}|{ruleCode}")));

    private async Task EnsureWebsiteAsync(Guid organizationId, Guid websiteId, CancellationToken ct) =>
        _ = await _websites.GetAsync(organizationId, websiteId, ct) ?? throw new NotFoundException("Website", websiteId);

    private async Task<CrawlJobRow> EnsureAuditAsync(Guid organizationId, Guid websiteId, Guid auditId, CancellationToken ct)
    {
        await EnsureWebsiteAsync(organizationId, websiteId, ct);
        var job = await _runs.GetDetailAsync(organizationId, auditId, ct);
        if (job is null || job.WebsiteId != websiteId)
        {
            throw new NotFoundException("Audit", auditId);
        }
        return job;
    }

    private static ValidationException Invalid(string field, string message) =>
        new(new Dictionary<string, string[]> { [field] = new[] { message } });
}
