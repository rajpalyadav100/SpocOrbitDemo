using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.AuditHistory;
using SpocOrbit.Platform.Application.Models.Crawl;
using SpocOrbit.Platform.Application.Models.Metadata;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Application.Seo.Metadata;
using SpocOrbit.Platform.Application.Seo.Technical;
using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Domain.Exceptions;

namespace SpocOrbit.Platform.Application.Services;

/// <summary>
/// DG-ON-005: Metadata and Heading analysis. Every call first proves the website belongs to the organization and the audit (crawl job)
/// belongs to that website (otherwise 404). A run is queued (one active run per audit), executed by the worker from stored page facts only,
/// persists findings into <c>seo_findings</c> (deduplicated by fingerprint) and an immutable per-run snapshot. All reads and the export use
/// that snapshot, so totals, pages and issues always describe one audit and never mix audit runs.
/// </summary>
public sealed class MetadataAnalysisService : IMetadataAnalysisService
{
    /// <summary>Analysis cap; larger audits fail safely instead of being half-analyzed.</summary>
    internal const int MaxPages = 10_000;

    private const int ExportBatch = 500;
    private const int ActualMaxLength = 500;

    internal const string GuidanceNote =
        "Length ranges are guidance, not a guaranteed ranking penalty. Multiple H1 elements are a structure observation, not a ranking penalty.";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly IMetadataAnalysisRepository _repo;
    private readonly ICrawlRunRepository _runs;
    private readonly IWebsiteRepository _websites;
    private readonly MetadataRuleEngine _engine;
    private readonly MetadataAnalysisOptions _options;
    private readonly IClock _clock;
    private readonly ILogger<MetadataAnalysisService> _logger;
    private readonly IAuditIssueRunStatusRepository _runStatuses;
    private readonly IIssueStatusService _issueStatus;

    public MetadataAnalysisService(IMetadataAnalysisRepository repo, ICrawlRunRepository runs, IWebsiteRepository websites, MetadataRuleEngine engine,
        MetadataAnalysisOptions options, IClock clock, ILogger<MetadataAnalysisService> logger, IAuditIssueRunStatusRepository runStatuses,
        IIssueStatusService issueStatus)
    {
        _runStatuses = runStatuses;
        _issueStatus = issueStatus;
        _repo = repo;
        _runs = runs;
        _websites = websites;
        _engine = engine;
        _options = options;
        _clock = clock;
        _logger = logger;
    }

    // ---- run ----

    public async Task<MetadataRunResultDto> RunAsync(Guid organizationId, Guid websiteId, Guid auditId, CancellationToken ct = default)
    {
        var job = await EnsureAuditAsync(organizationId, websiteId, auditId, ct);
        if ((CrawlJobStatus)job.Status != CrawlJobStatus.Completed)
        {
            throw new ConflictException("Metadata analysis can only run for a completed audit.");
        }
        if (await _repo.CountExtractedPagesAsync(organizationId, websiteId, auditId, ct) == 0)
        {
            throw new ConflictException("This audit has no extracted page facts. Run HTML extraction before analyzing metadata.");
        }

        var (id, created) = await _repo.TryEnqueueAsync(organizationId, websiteId, auditId, _clock.UtcNow, MetadataRuleCatalog.Version, ct);
        if (created)
        {
            _logger.LogInformation("Metadata analysis {EvaluationId} queued for crawl job {CrawlJobId}", id, auditId);
            return new MetadataRunResultDto(auditId, id, "Pending", "Metadata analysis queued.", false);
        }

        var active = await _repo.GetActiveAsync(organizationId, websiteId, auditId, ct);
        return new MetadataRunResultDto(auditId, id, active?.Status ?? "Pending", "An analysis of this audit is already queued or running.", true);
    }

    public async Task<int> ProcessPendingAsync(TimeSpan lease, CancellationToken ct = default)
    {
        var now = _clock.UtcNow;
        var item = await _repo.ClaimNextAsync(now, now - lease, ct);
        if (item is null) return 0;

        await ExecuteAsync(item, ct);
        return 1;
    }

    private async Task ExecuteAsync(MetadataWorkItem item, CancellationToken ct)
    {
        try
        {
            var rows = await _repo.LoadPagesAsync(item.OrganizationId, item.WebsiteId, item.CrawlJobId, MaxPages + 1, true, ct);
            if (rows.Count > MaxPages)
            {
                _logger.LogWarning("Metadata analysis {EvaluationId} rejected: crawl job {CrawlJobId} has more than {MaxPages} pages", item.Id, item.CrawlJobId, MaxPages);
                await _repo.FailAsync(item.Id, "TOO_MANY_PAGES", _clock.UtcNow, ct);
                return;
            }

            var audit = new MetadataAuditContext(rows.Select(MetadataPageFactory.Build).ToList());
            var outcomes = _engine.Evaluate(audit, _options, MetadataRuleCatalog.Definitions).ToList();

            var persisted = new List<MetadataRuleOutcome>();
            foreach (var outcome in outcomes)
            {
                persisted.Add(outcome.Failed ? outcome : await PersistAsync(item, outcome, ct));
            }

            var ok = persisted.Where(o => !o.Failed).ToList();
            var failed = persisted.Where(o => o.Failed).Select(o => o.Rule.RuleCode).ToList();
            var results = BuildResults(audit, ok, failed);
            var metadataIssues = results.Rules.Where(r => r.Group == MetadataGroups.Metadata).Sum(r => r.AffectedPages);
            var headingIssues = results.Rules.Where(r => r.Group == MetadataGroups.Heading).Sum(r => r.AffectedPages);

            await _repo.CompleteAsync(item.Id, failed.Count > 0 ? "CompletedWithErrors" : "Completed", results.Stats.PagesAnalyzed, metadataIssues,
                headingIssues, JsonSerializer.Serialize(results, Json), _clock.UtcNow, ct);

            _logger.LogInformation(
                "Metadata analysis {EvaluationId} for crawl job {CrawlJobId}: {Pages} page(s), {MetadataIssues} metadata and {HeadingIssues} heading issue(s), {Failed} failed rule(s)",
                item.Id, item.CrawlJobId, results.Stats.PagesAnalyzed, metadataIssues, headingIssues, failed.Count);
        }
        catch (OperationCanceledException)
        {
            throw; // shutdown: the run stays Running and is re-claimed after its lease expires
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Metadata analysis {EvaluationId} failed for crawl job {CrawlJobId}", item.Id, item.CrawlJobId);
            try
            {
                await _repo.FailAsync(item.Id, "ANALYSIS_FAILED", _clock.UtcNow, CancellationToken.None);
            }
            catch (Exception inner)
            {
                _logger.LogError(inner, "Could not mark metadata analysis {EvaluationId} as failed", item.Id);
            }
        }
    }

    /// <summary>Writes one rule's findings. A persistence failure marks only that rule Failed, never the whole run.</summary>
    private async Task<MetadataRuleOutcome> PersistAsync(MetadataWorkItem item, MetadataRuleOutcome outcome, CancellationToken ct)
    {
        var rule = outcome.Rule;
        try
        {
            foreach (var f in outcome.Findings)
            {
                await _repo.UpsertFindingAsync(item.OrganizationId, item.WebsiteId, item.CrawlJobId, rule.RuleCode, rule.RuleVersion, (int)SeoCategory.Content,
                    (int)rule.Severity, f.Url, f.Evidence, rule.RuleName, MetadataRuleEngine.Fingerprint(rule.RuleCode, f.Url), ct);
            }
            return outcome;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Persisting findings of metadata rule {RuleCode} failed for crawl job {CrawlJobId}", rule.RuleCode, item.CrawlJobId);
            return outcome with { Failed = true };
        }
    }

    private MetadataEvaluationResults BuildResults(MetadataAuditContext audit, IReadOnlyList<MetadataRuleOutcome> ok, IReadOnlyList<string> failed)
    {
        var analyzable = audit.Analyzable;
        static int H1(MetadataPage p) => p.Headings.Count(h => h.Level == 1);

        var stats = new MetadataStats(
            analyzable.Count,
            audit.Pages.Count - analyzable.Count,
            analyzable.Count(p => !string.IsNullOrWhiteSpace(p.Title)),
            analyzable.Count(p => !string.IsNullOrWhiteSpace(p.MetaDescription)),
            analyzable.Count(p => H1(p) > 0),
            analyzable.Count(p => p.Headings.Count > 0),
            analyzable.Count(p => H1(p) == 1),
            analyzable.Count(p => H1(p) > 1),
            analyzable.Count(p => H1(p) == 0));

        var rules = ok.Select(ToRuleResult).ToList();

        var counts = new Dictionary<Guid, (int M, int H)>();
        foreach (var r in rules)
        {
            foreach (var a in r.Affected)
            {
                counts.TryGetValue(a.CrawlPageId, out var c);
                counts[a.CrawlPageId] = r.Group == MetadataGroups.Metadata ? (c.M + 1, c.H) : (c.M, c.H + 1);
            }
        }

        var pages = audit.Pages.Select(p =>
        {
            counts.TryGetValue(p.CrawlPageId, out var c);
            return new MetadataPageEntry(p.CrawlPageId, TechnicalAnalysis.Classify(p.Technical, audit.Technical).Key, c.M, c.H);
        }).ToList();

        return new MetadataEvaluationResults(stats, rules, pages, failed,
            new MetadataGuidance(_options.TitleMinLength, _options.TitleMaxLength, _options.DescriptionMinLength, _options.DescriptionMaxLength));
    }

    private static MetadataRuleResult ToRuleResult(MetadataRuleOutcome o)
    {
        var affected = o.Findings
            .GroupBy(f => f.CrawlPageId).Select(g => g.First())
            .Select(f => new MetadataAffectedPage(f.CrawlPageId, f.Url, f.Evidence, Truncate(f.Actual), f.Expected))
            .ToList();
        var r = o.Rule;
        return new MetadataRuleResult(r.RuleCode, r.RuleName, r.Group, r.IssueKind, r.Category, r.Severity.ToString(), r.RuleVersion, r.Description,
            r.Recommendation, r.IsGuidance, affected.Count, affected);
    }

    private static string? Truncate(string? value) =>
        value is { Length: > ActualMaxLength } ? value[..ActualMaxLength] : value;

    // ---- reads ----

    public async Task<MetadataSummaryDto> GetSummaryAsync(Guid organizationId, Guid websiteId, Guid auditId, CancellationToken ct = default)
    {
        await EnsureAuditAsync(organizationId, websiteId, auditId, ct);
        var snap = await LoadSnapshotAsync(organizationId, websiteId, auditId, ct);
        if (snap is null)
        {
            var active = await _repo.GetActiveAsync(organizationId, websiteId, auditId, ct);
            return new MetadataSummaryDto(websiteId, auditId, active?.Status ?? "NotEvaluated", null, null, 0, 0, 0, 0, 0, 0, 0,
                Array.Empty<MetadataIssueTypeCountDto>(), new MetadataHeadingStructureDto(0, 0, 0, 0, 0, 0), new MetadataInsightsDto(0, 0, 0, 0, 0), null,
                GuidanceNote);
        }

        var (row, results) = snap.Value;
        var s = results.Stats;
        var total = s.PagesAnalyzed;

        string[] typeCodes = { "META-001", "META-002", "META-003", "META-004", "META-005", "META-006" };
        var byType = typeCodes
            .Select(code => results.Rules.FirstOrDefault(r => r.RuleCode == code))
            .Where(r => r is not null)
            .Select(r => new MetadataIssueTypeCountDto(r!.RuleCode, r.RuleName, r.AffectedPages))
            .ToList();

        var previous = (await _repo.ListLatestPerAuditAsync(organizationId, websiteId, 6, ct))
            .FirstOrDefault(e => e.CrawlJobId != auditId && e.CompletedAt is not null && row.CompletedAt is not null && e.CompletedAt < row.CompletedAt);

        return new MetadataSummaryDto(websiteId, auditId, row.Status, row.CompletedAt, row.RuleSetVersion, total, s.PagesNotAnalyzed, s.PagesWithTitle,
            s.PagesWithMetaDescription, s.PagesWithH1, row.MetadataIssues, row.HeadingIssues, byType,
            new MetadataHeadingStructureDto(s.SingleH1, s.MultipleH1, s.MissingH1, Pct(s.SingleH1, total), Pct(s.MultipleH1, total), Pct(s.MissingH1, total)),
            new MetadataInsightsDto(Pct(s.PagesWithTitle, total), Pct(s.PagesWithMetaDescription, total), Pct(s.PagesWithHeadings, total), s.MissingH1, s.MultipleH1),
            Changes(row, previous), GuidanceNote);
    }

    public async Task<PagedResult<MetadataPageDto>> ListPagesAsync(Guid organizationId, Guid websiteId, Guid auditId, MetadataPageFilter filter, int page,
        int pageSize, CancellationToken ct = default)
    {
        await EnsureAuditAsync(organizationId, websiteId, auditId, ct);
        var req = new PageRequest { Page = page, PageSize = pageSize };
        var snap = await LoadSnapshotAsync(organizationId, websiteId, auditId, ct);
        if (snap is null) return new PagedResult<MetadataPageDto>(Array.Empty<MetadataPageDto>(), req.Page, req.PageSize, 0);

        var entries = snap.Value.Results.Pages.GroupBy(e => e.Id).ToDictionary(g => g.Key, g => g.First());
        var rows = await _repo.LoadPagesAsync(organizationId, websiteId, auditId, MaxPages, false, ct);

        var items = rows.Select(r => ToPageItem(r, entries)).Where(i => MatchesPage(filter, i)).Select(i => i.Dto);
        var key = filter.SortBy?.ToLowerInvariant();
        var desc = filter.Descending;
        var ordered = key switch
        {
            "title" => Order(items, d => d.Title ?? string.Empty, desc, StringComparer.OrdinalIgnoreCase),
            "canonical" => Order(items, d => d.CanonicalUrl ?? string.Empty, desc, StringComparer.OrdinalIgnoreCase),
            "indexability" => Order(items, d => d.Indexability, desc, StringComparer.OrdinalIgnoreCase),
            "issues" => Order(items, d => d.IssueCount, desc),
            "wordcount" => Order(items, d => d.WordCount ?? -1, desc),
            "lastcrawled" => Order(items, d => d.LastCrawledAt ?? DateTimeOffset.MinValue, desc),
            "status" => Order(items, d => d.Status, desc, StringComparer.OrdinalIgnoreCase),
            _ => Order(items, d => d.Url, desc, StringComparer.Ordinal)
        };
        var all = ordered.ThenBy(d => d.Url, StringComparer.Ordinal).ThenBy(d => d.CrawlPageId).ToList();
        return new PagedResult<MetadataPageDto>(all.Skip(req.Offset).Take(req.PageSize).ToList(), req.Page, req.PageSize, all.Count);
    }

    public async Task<PagedResult<MetadataIssueDto>> ListIssuesAsync(Guid organizationId, Guid websiteId, Guid auditId, MetadataIssueFilter filter, int page,
        int pageSize, CancellationToken ct = default)
    {
        await EnsureAuditAsync(organizationId, websiteId, auditId, ct);
        var req = new PageRequest { Page = page, PageSize = pageSize };
        var snap = await LoadSnapshotAsync(organizationId, websiteId, auditId, ct);
        if (snap is null) return new PagedResult<MetadataIssueDto>(Array.Empty<MetadataIssueDto>(), req.Page, req.PageSize, 0);

        var all = FilterAndSortIssues(await BuildIssuesAsync(organizationId, websiteId, auditId, snap.Value, ct), filter);
        return new PagedResult<MetadataIssueDto>(all.Skip(req.Offset).Take(req.PageSize).ToList(), req.Page, req.PageSize, all.Count);
    }

    public async Task<MetadataIssueDetailDto> GetIssueAsync(Guid organizationId, Guid websiteId, Guid auditId, Guid issueId, CancellationToken ct = default)
    {
        await EnsureAuditAsync(organizationId, websiteId, auditId, ct);
        var (row, results, rule) = await FindIssueAsync(organizationId, websiteId, auditId, issueId, ct);

        var dates = await _repo.ListFindingDatesAsync(organizationId, websiteId, ct);
        var statuses = await StatusViewAsync(organizationId, websiteId, auditId, ct);
        var issue = ToIssue(rule, auditId, results.Stats.PagesAnalyzed, row, dates.FirstOrDefault(d => d.RuleCode == rule.RuleCode), statuses);

        MetadataExampleDto? example = null;
        if (rule.Affected.Count > 0)
        {
            var first = rule.Affected[0];
            var pageRow = (await _repo.LoadPagesByIdsAsync(organizationId, websiteId, auditId, new[] { first.CrawlPageId }, ct)).FirstOrDefault();
            example = new MetadataExampleDto(first.CrawlPageId, first.Url, pageRow?.PageTitle, first.Actual, first.Expected, first.Evidence,
                $"/api/v1/websites/{websiteId}/audits/{auditId}/page-facts/{first.CrawlPageId}");
        }

        var history = new List<MetadataIssueHistoryDto>();
        foreach (var e in await _repo.ListLatestPerAuditAsync(organizationId, websiteId, 6, ct))
        {
            var r = ParseResults(e).Rules.FirstOrDefault(x => x.RuleCode == rule.RuleCode);
            if (r is null || e.CompletedAt is null) continue;
            history.Add(new MetadataIssueHistoryDto(e.CrawlJobId, e.CompletedAt.Value, r.AffectedPages, r.AffectedPages == 0 ? "Resolved" : "Open"));
        }

        return new MetadataIssueDetailDto(issue, auditId, rule.RuleVersion, rule.Description, example, ToRecommendation(rule, results.Guidance),
            history.OrderByDescending(h => h.EvaluatedAt).ToList());
    }

    public async Task<OnPageIssueStatusUpdateDto> UpdateIssueStatusAsync(Guid organizationId, Guid userId, Guid websiteId, Guid auditId, Guid issueId, string status,
        CancellationToken ct = default)
    {
        await EnsureAuditAsync(organizationId, websiteId, auditId, ct);
        // GAP-24: the GAP-18 unified status applies to the rule across the website; IgnoredThisRun is this audit's overlay. Resolved only follows a verification.
        var name = OnPageRuleStatus.Normalize(status);
        var (_, _, rule) = await FindIssueAsync(organizationId, websiteId, auditId, issueId, ct);
        if (rule.AffectedPages == 0) throw new ConflictException("This issue affects no page in this audit, so there is nothing to update.");

        var view = await StatusViewAsync(organizationId, websiteId, auditId, ct);
        var changed = await OnPageRuleStatus.ApplyAsync(_issueStatus, _runStatuses, view, organizationId, userId, websiteId, auditId, AuditIssueModules.Metadata,
            rule.RuleCode, name, ct);

        // Structured, PII-free audit trail of the change (the actor is the authenticated caller of this organization's request).
        _logger.LogInformation("Metadata issue {RuleCode} set to {Status} for website {WebsiteId} ({Findings} finding(s)) in organization {OrganizationId}",
            rule.RuleCode, name, websiteId, changed, organizationId);
        return new OnPageIssueStatusUpdateDto(issueId, rule.RuleCode, name, changed);
    }

    public async Task<PagedResult<MetadataAffectedPageDto>> ListIssuePagesAsync(Guid organizationId, Guid websiteId, Guid auditId, Guid issueId,
        string? search, string? indexability, int page, int pageSize, CancellationToken ct = default)
    {
        await EnsureAuditAsync(organizationId, websiteId, auditId, ct);
        var (_, results, rule) = await FindIssueAsync(organizationId, websiteId, auditId, issueId, ct);
        var req = new PageRequest { Page = page, PageSize = pageSize };
        var entries = results.Pages.GroupBy(e => e.Id).ToDictionary(g => g.Key, g => g.First());

        string IndexOf(Guid id) => entries.TryGetValue(id, out var e) ? e.Ind : "Unknown";

        var filtered = rule.Affected
            .Where(a => IsAll(indexability) || string.Equals(IndexOf(a.CrawlPageId), indexability, StringComparison.OrdinalIgnoreCase))
            .Where(a => string.IsNullOrWhiteSpace(search)
                        || a.Url.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase)
                        || a.Evidence.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase))
            .OrderBy(a => a.Url, StringComparer.Ordinal).ThenBy(a => a.CrawlPageId)
            .ToList();

        var slice = filtered.Skip(req.Offset).Take(req.PageSize).ToList();
        var rows = slice.Count == 0
            ? new Dictionary<Guid, MetadataPageRow>()
            : (await _repo.LoadPagesByIdsAsync(organizationId, websiteId, auditId, slice.Select(a => a.CrawlPageId).ToList(), ct))
                .GroupBy(r => r.CrawlPageId).ToDictionary(g => g.Key, g => g.First());

        var items = slice.Select(a =>
        {
            rows.TryGetValue(a.CrawlPageId, out var r);
            return new MetadataAffectedPageDto(a.CrawlPageId, a.Url, r?.PageTitle, IndexOf(a.CrawlPageId), r?.WordCount, r?.FetchedAt, a.Evidence, a.Actual, a.Expected);
        }).ToList();
        return new PagedResult<MetadataAffectedPageDto>(items, req.Page, req.PageSize, filtered.Count);
    }

    public async Task<IReadOnlyList<MetadataRecommendationDto>> ListRecommendationsAsync(Guid organizationId, Guid websiteId, Guid auditId,
        CancellationToken ct = default)
    {
        await EnsureAuditAsync(organizationId, websiteId, auditId, ct);
        var snap = await LoadSnapshotAsync(organizationId, websiteId, auditId, ct);
        if (snap is null) return Array.Empty<MetadataRecommendationDto>();

        return snap.Value.Results.Rules
            .Where(r => r.AffectedPages > 0)
            .OrderBy(r => r.Group, StringComparer.Ordinal).ThenByDescending(r => SeverityRank(r.Severity)).ThenByDescending(r => r.AffectedPages)
            .ThenBy(r => r.RuleCode, StringComparer.Ordinal)
            .Select(r => ToRecommendation(r, snap.Value.Results.Guidance))
            .ToList();
    }

    // ---- export ----

    public async Task<MetadataExportDto> PrepareExportAsync(Guid organizationId, Guid websiteId, Guid auditId, string scope, MetadataPageFilter pageFilter,
        MetadataIssueFilter issueFilter, CancellationToken ct = default)
    {
        await EnsureAuditAsync(organizationId, websiteId, auditId, ct);
        var snap = await LoadSnapshotAsync(organizationId, websiteId, auditId, ct)
                   ?? throw new ConflictException("Run a metadata analysis for this audit before exporting.");

        var stamp = (snap.Row.CompletedAt ?? _clock.UtcNow).ToString("yyyyMMdd");
        if (string.Equals(scope, MetadataExportScopes.Issues, StringComparison.OrdinalIgnoreCase))
        {
            var issues = FilterAndSortIssues(await BuildIssuesAsync(organizationId, websiteId, auditId, snap, ct), issueFilter);
            return new MetadataExportDto($"metadata-issues-{stamp}.csv", async (stream, token) =>
            {
                await using var w = new StreamWriter(stream, new UTF8Encoding(false), 4096, leaveOpen: true);
                await w.WriteLineAsync("Rule Code,Rule Name,Issue Type,Category,Severity,Affected Pages,Affected %,Status,First Detected,Last Detected,Recommendation");
                foreach (var i in issues)
                {
                    token.ThrowIfCancellationRequested();
                    await w.WriteLineAsync(string.Join(',', Cell(i.RuleCode), Cell(i.RuleName), Cell(i.IssueType), Cell(i.Category), Cell(i.Severity),
                        i.AffectedPages.ToString(), i.AffectedPercentage.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture), Cell(i.Status),
                        Cell(i.FirstDetectedAt?.ToString("O")), Cell(i.LastDetectedAt?.ToString("O")), Cell(i.Recommendation)));
                }
                await w.FlushAsync(token);
            });
        }

        if (!string.Equals(scope, MetadataExportScopes.Pages, StringComparison.OrdinalIgnoreCase))
        {
            throw Invalid("scope", "Scope must be pages or issues.");
        }

        var entries = snap.Results.Pages.GroupBy(e => e.Id).ToDictionary(g => g.Key, g => g.First());
        return new MetadataExportDto($"metadata-pages-{stamp}.csv", async (stream, token) =>
        {
            await using var w = new StreamWriter(stream, new UTF8Encoding(false), 4096, leaveOpen: true);
            await w.WriteLineAsync("Page URL,Title,Canonical,Indexability,Issues,Word Count,Last Crawled,Status,Content Type");

            // Keyset batches (ordered by URL): the audit is never held in memory.
            string? afterUrl = null;
            Guid? afterId = null;
            while (true)
            {
                token.ThrowIfCancellationRequested();
                var batch = await _repo.LoadPageBatchAsync(organizationId, websiteId, auditId, afterUrl, afterId, ExportBatch, token);
                foreach (var r in batch)
                {
                    var item = ToPageItem(r, entries);
                    if (!MatchesPage(pageFilter, item)) continue;
                    var d = item.Dto;
                    await w.WriteLineAsync(string.Join(',', Cell(d.Url), Cell(d.Title), Cell(d.CanonicalUrl), Cell(d.Indexability), d.IssueCount.ToString(),
                        d.WordCount?.ToString() ?? string.Empty, Cell(d.LastCrawledAt?.ToString("O")), Cell(d.Status), Cell(d.ContentType)));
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

    private sealed record PageItem(MetadataPageDto Dto, int Metadata, int Heading);

    private static PageItem ToPageItem(MetadataPageRow r, IReadOnlyDictionary<Guid, MetadataPageEntry> entries)
    {
        entries.TryGetValue(r.CrawlPageId, out var e);
        var hasFacts = r.ExtractionStatus == (int)ExtractionStatus.Completed;
        var dto = new MetadataPageDto(r.CrawlPageId, r.Url, hasFacts ? r.PageTitle : null, hasFacts ? r.CanonicalUrl : null, e?.Ind ?? "Unknown",
            (e?.M ?? 0) + (e?.H ?? 0), hasFacts ? r.WordCount : null, r.FetchedAt, StatusLabel(r.ExtractionStatus), r.ContentType);
        return new PageItem(dto, e?.M ?? 0, e?.H ?? 0);
    }

    private static string StatusLabel(int? s) => s switch
    {
        (int)ExtractionStatus.Completed => "Analyzed",
        (int)ExtractionStatus.Failed => "Failed",
        (int)ExtractionStatus.Skipped => "Skipped",
        (int)ExtractionStatus.Pending => "Pending",
        _ => "NotExtracted"
    };

    private static bool MatchesPage(MetadataPageFilter f, PageItem i)
    {
        var d = i.Dto;
        if (!string.IsNullOrWhiteSpace(f.Search))
        {
            var q = f.Search.Trim();
            if (!d.Url.Contains(q, StringComparison.OrdinalIgnoreCase) && !(d.Title?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false)) return false;
        }
        if (!IsAll(f.Status) && !string.Equals(d.Status, f.Status, StringComparison.OrdinalIgnoreCase)) return false;
        if (!IsAll(f.Indexability) && !string.Equals(d.Indexability, f.Indexability, StringComparison.OrdinalIgnoreCase)) return false;
        if (!IsAll(f.ContentType) && !(d.ContentType?.StartsWith(f.ContentType!.Trim(), StringComparison.OrdinalIgnoreCase) ?? false)) return false;
        return f.IssueCategory?.Trim().ToLowerInvariant() switch
        {
            "metadata" => i.Metadata > 0,
            "heading" => i.Heading > 0,
            "none" => i.Metadata + i.Heading == 0,
            _ => true
        };
    }

    private static IOrderedEnumerable<T> Order<T, TKey>(IEnumerable<T> source, Func<T, TKey> key, bool desc, IComparer<TKey>? comparer = null) =>
        desc ? source.OrderByDescending(key, comparer) : source.OrderBy(key, comparer);

    private async Task<IReadOnlyList<MetadataIssueDto>> BuildIssuesAsync(Guid organizationId, Guid websiteId, Guid auditId,
        (MetadataEvaluationRow Row, MetadataEvaluationResults Results) snap, CancellationToken ct)
    {
        var dates = (await _repo.ListFindingDatesAsync(organizationId, websiteId, ct)).GroupBy(d => d.RuleCode).ToDictionary(g => g.Key, g => g.First());
        var statuses = await StatusViewAsync(organizationId, websiteId, auditId, ct);
        return snap.Results.Rules
            .Select(r => ToIssue(r, auditId, snap.Results.Stats.PagesAnalyzed, snap.Row, dates.GetValueOrDefault(r.RuleCode), statuses))
            .ToList();
    }

    /// <summary>GAP-24: the website-wide rule statuses and this audit's overlays.</summary>
    private async Task<RuleStatusView> StatusViewAsync(Guid organizationId, Guid websiteId, Guid auditId, CancellationToken ct) =>
        await OnPageRuleStatus.LoadAsync(await _repo.ListRuleStatusesAsync(organizationId, websiteId, ct), _runStatuses, organizationId, websiteId, auditId,
            AuditIssueModules.Metadata, ct);

    private static MetadataIssueDto ToIssue(MetadataRuleResult r, Guid auditId, int pagesAnalyzed, MetadataEvaluationRow row, MetadataFindingDateRow? dates,
        RuleStatusView statuses)
    {
        var first = r.Affected.FirstOrDefault();
        var sample = first is null ? null : $"{r.AffectedPages} page(s), e.g. {first.Url}: {first.Evidence}";
        var firstDetected = dates is null ? row.CompletedAt : (row.CompletedAt is { } c && c < dates.FirstSeenAt ? c : dates.FirstSeenAt);
        return new MetadataIssueDto(StableId(auditId, r.RuleCode), r.RuleCode, r.RuleName, r.Group, r.IssueKind, r.Category, r.Severity, r.AffectedPages,
            Pct(r.AffectedPages, pagesAnalyzed), statuses.For(r.RuleCode, r.AffectedPages), sample, r.Recommendation, r.IsGuidance, firstDetected,
            row.CompletedAt);
    }

    private static IReadOnlyList<MetadataIssueDto> FilterAndSortIssues(IReadOnlyList<MetadataIssueDto> issues, MetadataIssueFilter f)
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
        if (!IsAll(f.IssueType)) q = q.Where(i => string.Equals(i.IssueType, f.IssueType, StringComparison.OrdinalIgnoreCase));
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

    private async Task<(MetadataEvaluationRow Row, MetadataEvaluationResults Results, MetadataRuleResult Rule)> FindIssueAsync(Guid organizationId,
        Guid websiteId, Guid auditId, Guid issueId, CancellationToken ct)
    {
        var snap = await LoadSnapshotAsync(organizationId, websiteId, auditId, ct) ?? throw new NotFoundException("Metadata issue", issueId);
        var rule = snap.Results.Rules.FirstOrDefault(r => StableId(auditId, r.RuleCode) == issueId) ?? throw new NotFoundException("Metadata issue", issueId);
        return (snap.Row, snap.Results, rule);
    }

    private MetadataRecommendationDto ToRecommendation(MetadataRuleResult r, MetadataGuidance g)
    {
        var guidance = r.RuleCode switch
        {
            "META-005" => $"Title guidance: {g.TitleMin}-{g.TitleMax} characters (guidance, not a ranking penalty).",
            "META-006" => $"Meta description guidance: {g.DescriptionMin}-{g.DescriptionMax} characters (guidance, not a ranking penalty).",
            _ => null
        };
        var action = r.AffectedPages == 0 ? "No action needed." : $"Update {r.AffectedPages} affected page(s): {r.Recommendation}";
        return new MetadataRecommendationDto(r.RuleCode, r.RuleName, r.Group, r.Severity, r.AffectedPages, r.Recommendation, guidance, action);
    }

    private async Task<(MetadataEvaluationRow Row, MetadataEvaluationResults Results)?> LoadSnapshotAsync(Guid organizationId, Guid websiteId, Guid auditId,
        CancellationToken ct)
    {
        var row = await _repo.GetLatestCompletedAsync(organizationId, websiteId, auditId, ct);
        return row is null ? null : (row, ParseResults(row));
    }

    private MetadataEvaluationResults ParseResults(MetadataEvaluationRow e)
    {
        var empty = new MetadataEvaluationResults(new MetadataStats(0, 0, 0, 0, 0, 0, 0, 0, 0), Array.Empty<MetadataRuleResult>(),
            Array.Empty<MetadataPageEntry>(), Array.Empty<string>(),
            new MetadataGuidance(_options.TitleMinLength, _options.TitleMaxLength, _options.DescriptionMinLength, _options.DescriptionMaxLength));
        if (string.IsNullOrWhiteSpace(e.ResultsJson)) return empty;
        try
        {
            return JsonSerializer.Deserialize<MetadataEvaluationResults>(e.ResultsJson, Json) ?? empty;
        }
        catch (JsonException)
        {
            return empty;
        }
    }

    /// <summary>Percentage change versus the previous analyzed audit; a metric with a zero previous value is omitted.</summary>
    private static IReadOnlyDictionary<string, double>? Changes(MetadataEvaluationRow cur, MetadataEvaluationRow? prev)
    {
        if (prev is null) return null;
        var map = new Dictionary<string, double>();
        void Add(string key, int now, int before)
        {
            if (before != 0) map[key] = Math.Round(100.0 * (now - before) / before, 1);
        }
        Add("pagesAnalyzed", cur.PagesAnalyzed, prev.PagesAnalyzed);
        Add("metadataIssues", cur.MetadataIssues, prev.MetadataIssues);
        Add("headingIssues", cur.HeadingIssues, prev.HeadingIssues);
        return map.Count == 0 ? null : map;
    }

    private static double Pct(int part, int total) => total == 0 ? 0 : Math.Round(100.0 * part / total, 1);

    private static bool IsAll(string? v) => string.IsNullOrWhiteSpace(v) || v.Equals("All", StringComparison.OrdinalIgnoreCase);

    private static int SeverityRank(string severity) => Enum.TryParse<SeoSeverity>(severity, true, out var s) ? (int)s : -1;

    /// <summary>Stable per audit and rule, so an issue link survives a rerun of the same audit.</summary>
    internal static Guid StableId(Guid auditId, string ruleCode) =>
        new(MD5.HashData(Encoding.UTF8.GetBytes($"meta|{auditId:N}|{ruleCode}")));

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
