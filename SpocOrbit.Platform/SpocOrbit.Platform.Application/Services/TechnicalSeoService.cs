using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.AuditHistory;
using SpocOrbit.Platform.Application.Models.Crawl;
using SpocOrbit.Platform.Application.Models.Technical;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Application.Seo;
using SpocOrbit.Platform.Application.Seo.Technical;
using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Domain.Exceptions;

namespace SpocOrbit.Platform.Application.Services;

/// <summary>
/// DG-ON-004: Technical SEO and Indexability rule engine. Every call first proves the website belongs to the organization and the
/// audit (crawl job) belongs to that website (otherwise 404). Evaluation reads only stored crawl pages and page facts, never re-crawls,
/// persists findings into <c>seo_findings</c> (deduplicated by fingerprint) and an immutable snapshot used for audit-scoped counts and trends.
/// </summary>
public sealed class TechnicalSeoService : ITechnicalSeoService
{
    /// <summary>Synchronous evaluation cap; larger audits are rejected rather than half-evaluated.</summary>
    internal const int MaxPages = 10_000;

    internal const string ScoreNote = "SpocOrbit heuristic: share of crawled pages classified Indexable. It is not a search-engine measurement.";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly ITechnicalSeoRepository _repo;
    private readonly ICrawlRunRepository _runs;
    private readonly IWebsiteRepository _websites;
    private readonly TechnicalRuleEngine _engine;
    private readonly IClock _clock;
    private readonly ILogger<TechnicalSeoService> _logger;
    private readonly IAuditIssueRunStatusRepository _runStatuses;
    private readonly IIssueStatusService _issueStatus;

    public TechnicalSeoService(ITechnicalSeoRepository repo, ICrawlRunRepository runs, IWebsiteRepository websites,
        TechnicalRuleEngine engine, IClock clock, ILogger<TechnicalSeoService> logger, IAuditIssueRunStatusRepository runStatuses, IIssueStatusService issueStatus)
    {
        _runStatuses = runStatuses;
        _issueStatus = issueStatus;
        _repo = repo;
        _runs = runs;
        _websites = websites;
        _engine = engine;
        _clock = clock;
        _logger = logger;
    }

    // ---- rules ----

    public async Task<IReadOnlyList<TechnicalRuleDto>> ListRulesAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default)
    {
        await EnsureWebsiteAsync(organizationId, websiteId, ct);
        var (defs, overrides) = await LoadRulesAsync(organizationId, ct);
        return defs.OrderBy(d => d.RuleCode, StringComparer.Ordinal).Select(d => ToDto(d, overrides.ContainsKey(d.RuleCode))).ToList();
    }

    public async Task<TechnicalRuleDto> GetRuleAsync(Guid organizationId, Guid websiteId, string ruleCode, CancellationToken ct = default)
    {
        await EnsureWebsiteAsync(organizationId, websiteId, ct);
        var (defs, overrides) = await LoadRulesAsync(organizationId, ct);
        var def = Find(defs, ruleCode);
        return ToDto(def, overrides.ContainsKey(def.RuleCode));
    }

    public async Task<TechnicalRuleDto> UpdateRuleAsync(Guid organizationId, Guid websiteId, string ruleCode, bool enabled, string? severity,
        JsonElement? configuration, CancellationToken ct = default)
    {
        await EnsureWebsiteAsync(organizationId, websiteId, ct);
        var (defs, _) = await LoadRulesAsync(organizationId, ct);
        var def = Find(defs, ruleCode);

        // GAP-05: a duplicate TECH rule is disabled by its rule definition (V092); its check is owned by another module.
        if (enabled && SeoRuleOwnership.Find(def.RuleCode) is { } alias)
        {
            throw Invalid("enabled", $"{def.RuleCode} cannot be enabled: this check is reported by {alias.OwnerCode}.");
        }

        int? sev = null;
        if (!string.IsNullOrWhiteSpace(severity))
        {
            if (!Enum.TryParse<SeoSeverity>(severity, true, out var parsed) || !Enum.IsDefined(parsed))
            {
                throw Invalid("severity", "Severity must be Error, Warning or Info.");
            }
            sev = (int)parsed;
        }

        var configJson = ValidateConfiguration(def.RuleCode, configuration);
        await _repo.UpsertOverrideAsync(organizationId, def.RuleCode, enabled, sev, configJson, _clock.UtcNow, ct);

        _logger.LogInformation("Technical rule {RuleCode} configuration updated (enabled {Enabled})", def.RuleCode, enabled);
        return await GetRuleAsync(organizationId, websiteId, def.RuleCode, ct);
    }

    // ---- evaluation ----

    public async Task<TechnicalEvaluationResultDto> EvaluateAsync(Guid organizationId, Guid websiteId, Guid crawlJobId,
        IReadOnlyList<string>? ruleCodes, bool forceReevaluation, CancellationToken ct = default)
    {
        var job = await EnsureAuditAsync(organizationId, websiteId, crawlJobId, ct);
        if ((CrawlJobStatus)job.Status != CrawlJobStatus.Completed)
        {
            throw new ConflictException("Technical SEO evaluation can only run for a completed audit.");
        }

        var (defs, _) = await LoadRulesAsync(organizationId, ct);
        var selected = SelectRules(defs, ruleCodes);

        if (!forceReevaluation)
        {
            var existing = await _repo.GetLatestEvaluationAsync(organizationId, websiteId, crawlJobId, ct);
            if (existing is not null)
            {
                return ToResult(existing, ParseResults(existing).FailedRules, alreadyEvaluated: true);
            }
        }

        if (await _repo.CountExtractedPagesAsync(organizationId, websiteId, crawlJobId, ct) == 0)
        {
            throw new ConflictException("This audit has no extracted page facts. Run HTML extraction before evaluating technical SEO.");
        }

        var rows = await _repo.LoadPagesAsync(organizationId, websiteId, crawlJobId, MaxPages + 1, ct);
        if (rows.Count > MaxPages)
        {
            throw new ConflictException($"This audit has more than {MaxPages} pages, which is above the evaluation limit.");
        }

        var started = _clock.UtcNow;
        var audit = new TechnicalAuditContext(rows.Select(TechnicalPageFactory.Build).ToList());
        var outcomes = _engine.Evaluate(audit, selected, crawlJobId).ToList();

        var persisted = new List<TechnicalRuleOutcome>();
        foreach (var outcome in outcomes)
        {
            persisted.Add(outcome.Failed ? outcome : await PersistAsync(organizationId, websiteId, crawlJobId, outcome, ct));
        }

        var ok = persisted.Where(o => !o.Failed).ToList();
        var failed = persisted.Where(o => o.Failed).Select(o => o.Rule.RuleCode).ToList();
        var findings = ok.SelectMany(o => o.Findings.Select(f => (o.Rule, Finding: f))).ToList();
        var breakdown = TechnicalAnalysis.Breakdown(audit);
        var results = new TechnicalEvaluationResults(
            ok.Select(ToRuleResult).ToList(),
            findings.GroupBy(f => f.Rule.Category).OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal)
                .Select(g => new TechnicalCategoryCountDto(g.Key, g.Count())).ToList(),
            breakdown,
            failed);

        var row = new TechnicalEvaluationRow
        {
            Id = Guid.NewGuid(),
            CrawlJobId = crawlJobId,
            RuleSetVersion = RuleSetVersion(selected),
            Status = failed.Count > 0 ? "CompletedWithErrors" : "Completed",
            RulesEvaluated = ok.Count,
            PagesAnalyzed = audit.Pages.Count(p => p.HasFacts),
            Errors = findings.Count(f => f.Rule.Severity == SeoSeverity.Error),
            Warnings = findings.Count(f => f.Rule.Severity == SeoSeverity.Warning),
            Info = findings.Count(f => f.Rule.Severity == SeoSeverity.Info),
            IndexabilityScore = TechnicalAnalysis.Score(breakdown, audit.Pages.Count),
            ResultsJson = JsonSerializer.Serialize(results, Json),
            StartedAt = started,
            CompletedAt = _clock.UtcNow
        };
        await _repo.InsertEvaluationAsync(organizationId, websiteId, row, ct);

        _logger.LogInformation("Technical SEO evaluation for crawl job {CrawlJobId}: {Rules} rule(s), {Pages} page(s), {Issues} issue(s), {Failed} failed rule(s)",
            crawlJobId, row.RulesEvaluated, row.PagesAnalyzed, findings.Count, failed.Count);
        return ToResult(row, failed, alreadyEvaluated: false);
    }

    /// <summary>Writes one rule's findings. A persistence failure marks only that rule Failed (AC11), never the whole run.</summary>
    private async Task<TechnicalRuleOutcome> PersistAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, TechnicalRuleOutcome outcome,
        CancellationToken ct)
    {
        var rule = outcome.Rule;
        try
        {
            var category = (int)TechnicalCategories.ToSeoCategory(rule.Category);
            foreach (var f in outcome.Findings)
            {
                await _repo.UpsertFindingAsync(organizationId, websiteId, crawlJobId, rule.RuleCode, rule.RuleVersion, category,
                    (int)rule.Severity, f.Url, f.Evidence, rule.RuleName, TechnicalRuleEngine.Fingerprint(rule.RuleCode, f.Url), ct);
            }
            return outcome;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Persisting findings of technical rule {RuleCode} failed for crawl job {CrawlJobId}", rule.RuleCode, crawlJobId);
            return outcome with { Failed = true };
        }
    }

    // ---- reads ----

    public async Task<TechnicalSummaryDto> GetSummaryAsync(Guid organizationId, Guid websiteId, Guid? crawlJobId, CancellationToken ct = default)
    {
        await EnsureWebsiteAsync(organizationId, websiteId, ct);
        if (crawlJobId is { } id)
        {
            await EnsureAuditAsync(organizationId, websiteId, id, ct);
        }

        var (defs, _) = await LoadRulesAsync(organizationId, ct);
        var enabled = defs.Count(d => d.IsEnabled);
        var evaluation = await _repo.GetLatestEvaluationAsync(organizationId, websiteId, crawlJobId, ct);
        var history = await _repo.ListLatestPerJobAsync(organizationId, websiteId, 6, ct);

        var recent = history.Take(5).Select(ToRun).ToList();
        var trend = history.OrderBy(e => e.CompletedAt).Select(ToTrend).ToList();

        if (evaluation is null)
        {
            return new TechnicalSummaryDto(websiteId, crawlJobId, "NotEvaluated", enabled, 0, 0, 0, 0, 0, 0, null, ScoreNote, null,
                Array.Empty<TechnicalCategoryCountDto>(), Array.Empty<TechnicalIndexabilityCountDto>(), Array.Empty<string>(), recent, trend, null);
        }

        var results = ParseResults(evaluation);
        var previous = history.Where(e => e.CrawlJobId != evaluation.CrawlJobId && e.CompletedAt < evaluation.CompletedAt)
            .OrderByDescending(e => e.CompletedAt).FirstOrDefault();
        return new TechnicalSummaryDto(websiteId, evaluation.CrawlJobId, "Completed", enabled, evaluation.RulesEvaluated, evaluation.PagesAnalyzed,
            evaluation.Errors + evaluation.Warnings + evaluation.Info, evaluation.Errors, evaluation.Warnings, evaluation.Info,
            evaluation.IndexabilityScore, ScoreNote, Changes(evaluation, previous), results.Categories, results.Indexability, results.FailedRules,
            recent, trend, evaluation.CompletedAt);
    }

    public async Task<PagedResult<TechnicalFindingDto>> ListFindingsAsync(Guid organizationId, Guid websiteId, Guid? crawlJobId,
        TechnicalFindingFilter filter, int page, int pageSize, CancellationToken ct = default)
    {
        await EnsureWebsiteAsync(organizationId, websiteId, ct);
        if (crawlJobId is { } id)
        {
            await EnsureAuditAsync(organizationId, websiteId, id, ct);
        }

        var req = new PageRequest { Page = page, PageSize = pageSize };
        var evaluation = await _repo.GetLatestEvaluationAsync(organizationId, websiteId, crawlJobId, ct);
        if (evaluation is null)
        {
            return new PagedResult<TechnicalFindingDto>(Array.Empty<TechnicalFindingDto>(), req.Page, req.PageSize, 0);
        }

        var ordered = await FilterFindingsAsync(organizationId, websiteId, evaluation, filter, ct);
        return new PagedResult<TechnicalFindingDto>(ordered.Skip(req.Offset).Take(req.PageSize).ToList(), req.Page, req.PageSize, ordered.Count);
    }

    public async Task<OnPageIssueStatusUpdateDto> UpdateFindingStatusAsync(Guid organizationId, Guid userId, Guid websiteId, Guid crawlJobId, Guid findingId,
        string status, CancellationToken ct = default)
    {
        await EnsureAuditAsync(organizationId, websiteId, crawlJobId, ct);
        // GAP-24: the GAP-18 unified status applies to the rule across the website; IgnoredThisRun is this audit's overlay. Resolved only follows a verification.
        var name = OnPageRuleStatus.Normalize(status);

        // The id is per evaluation: only the audit's latest evaluation is matched, so a finding of a replaced evaluation is a 404.
        var evaluation = await _repo.GetLatestEvaluationAsync(organizationId, websiteId, crawlJobId, ct) ?? throw new NotFoundException("Technical finding", findingId);
        var rule = ParseResults(evaluation).Rules.FirstOrDefault(r => StableId(evaluation.Id, r.RuleCode) == findingId)
                   ?? throw new NotFoundException("Technical finding", findingId);
        if (rule.AffectedPages == 0) throw new ConflictException("This finding affects no page in this audit, so there is nothing to update.");

        var view = await StatusViewAsync(organizationId, websiteId, crawlJobId, ct);
        var changed = await OnPageRuleStatus.ApplyAsync(_issueStatus, _runStatuses, view, organizationId, userId, websiteId, crawlJobId,
            AuditIssueModules.TechnicalSeo, rule.RuleCode, name, ct);

        // Structured, PII-free audit trail of the change (the actor is the authenticated caller of this organization's request).
        _logger.LogInformation("Technical finding {RuleCode} set to {Status} for website {WebsiteId} ({Findings} finding(s)) in organization {OrganizationId}",
            rule.RuleCode, name, websiteId, changed, organizationId);
        return new OnPageIssueStatusUpdateDto(findingId, rule.RuleCode, name, changed);
    }

    /// <summary>GAP-24: the website-wide rule statuses and the audit's overlays.</summary>
    private async Task<RuleStatusView> StatusViewAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct) =>
        await OnPageRuleStatus.LoadAsync(await _repo.ListRuleStatusesAsync(organizationId, websiteId, ct), _runStatuses, organizationId, websiteId, crawlJobId,
            AuditIssueModules.TechnicalSeo, ct);

    /// <summary>Filtered and ordered findings of one evaluation; shared by the list and the export (GAP-05) so both return the same rows.
    /// GAP-24: the status is the rule's unified status (or this audit's overlay); Resolved when nothing is affected.</summary>
    private async Task<List<TechnicalFindingDto>> FilterFindingsAsync(Guid organizationId, Guid websiteId, TechnicalEvaluationRow evaluation,
        TechnicalFindingFilter filter, CancellationToken ct)
    {
        var statuses = await StatusViewAsync(organizationId, websiteId, evaluation.CrawlJobId, ct);
        IEnumerable<TechnicalFindingDto> q = ParseResults(evaluation).Rules.Select(r =>
            new TechnicalFindingDto(StableId(evaluation.Id, r.RuleCode), r.RuleCode, r.RuleName, r.RuleVersion, r.Category, r.Severity,
                r.AffectedPages, statuses.For(r.RuleCode, r.AffectedPages), r.Evidence, r.Recommendation));

        if (!string.IsNullOrWhiteSpace(filter.Severity)) q = q.Where(r => r.Severity.Equals(filter.Severity, StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(filter.Category)) q = q.Where(r => r.Category.Equals(filter.Category, StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(filter.Status)) q = q.Where(r => r.Status.Equals(filter.Status, StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(filter.RuleCode)) q = q.Where(r => r.RuleCode.Equals(filter.RuleCode, StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var s = filter.Search.Trim();
            q = q.Where(r => r.RuleCode.Contains(s, StringComparison.OrdinalIgnoreCase) || r.RuleName.Contains(s, StringComparison.OrdinalIgnoreCase)
                || (r.Evidence?.Contains(s, StringComparison.OrdinalIgnoreCase) ?? false));
        }

        return OrderFindings(q, filter).ToList();
    }

    /// <summary>Deterministic order. Default: most severe, then most affected pages, then code. With a sort field: that field, then code.</summary>
    private static IEnumerable<TechnicalFindingDto> OrderFindings(IEnumerable<TechnicalFindingDto> q, TechnicalFindingFilter f)
    {
        IOrderedEnumerable<TechnicalFindingDto> ordered = f.SortBy?.ToLowerInvariant() switch
        {
            "rulecode" => f.Descending ? q.OrderByDescending(r => r.RuleCode, StringComparer.Ordinal) : q.OrderBy(r => r.RuleCode, StringComparer.Ordinal),
            "category" => f.Descending ? q.OrderByDescending(r => r.Category, StringComparer.Ordinal) : q.OrderBy(r => r.Category, StringComparer.Ordinal),
            "severity" => f.Descending ? q.OrderByDescending(r => SeverityRank(r.Severity)) : q.OrderBy(r => SeverityRank(r.Severity)),
            "affectedpages" => f.Descending ? q.OrderByDescending(r => r.AffectedPages) : q.OrderBy(r => r.AffectedPages),
            _ => q.OrderByDescending(r => SeverityRank(r.Severity)).ThenByDescending(r => r.AffectedPages)
        };
        return ordered.ThenBy(r => r.RuleCode, StringComparer.Ordinal);
    }

    public async Task<PagedResult<object>> ListPageAnalysisAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, string kind, string? search,
        string? statusFilter, bool descending, int page, int pageSize, CancellationToken ct = default)
    {
        var canonicalKind = TechnicalAnalysisKinds.All.FirstOrDefault(k => k.Equals(kind, StringComparison.OrdinalIgnoreCase))
                            ?? throw Invalid("kind", $"Unsupported analysis '{kind}'.");
        await EnsureAuditAsync(organizationId, websiteId, crawlJobId, ct);

        var ordered = await BuildAnalysisRowsAsync(organizationId, websiteId, crawlJobId, canonicalKind, search, statusFilter, descending, ct);
        var req = new PageRequest { Page = page, PageSize = pageSize };
        return new PagedResult<object>(ordered.Skip(req.Offset).Take(req.PageSize).ToList(), req.Page, req.PageSize, ordered.Count);
    }

    /// <summary>Filtered and URL-ordered rows of one analysis tab (computed from stored facts, capped at <see cref="MaxPages"/>); shared by the
    /// list and the export (GAP-05). The caller has already proven ownership and resolved <paramref name="canonicalKind"/>.</summary>
    private async Task<List<object>> BuildAnalysisRowsAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, string canonicalKind, string? search,
        string? statusFilter, bool descending, CancellationToken ct)
    {
        var rows = await _repo.LoadPagesAsync(organizationId, websiteId, crawlJobId, MaxPages, ct);
        var audit = new TechnicalAuditContext(rows.Select(TechnicalPageFactory.Build).ToList());
        var (defs, _) = await LoadRulesAsync(organizationId, ct);
        var maxHops = Math.Max(1, new TechnicalRuleConfig(defs.FirstOrDefault(d => d.RuleCode == "TECH-006")?.Configuration).GetInt("maxHops", 1));

        // (sort url, tiebreak id, row, value matched by the tab's status filter)
        IEnumerable<(string Url, Guid Id, object Row, string Filter)> q = canonicalKind switch
        {
            TechnicalAnalysisKinds.Indexability => audit.Pages.Select(p => IndexabilityRow(p, audit)),
            TechnicalAnalysisKinds.Canonicals => audit.Analyzable.Select(p => CanonicalRow(p, audit)),
            TechnicalAnalysisKinds.Redirects => audit.Pages.Where(p => p.IsRedirected).Select(p => RedirectRow(p, audit, maxHops)),
            TechnicalAnalysisKinds.Robots => audit.Analyzable.Select(RobotsRow),
            _ => audit.Pages.Select(HeadersRow)
        };

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim();
            q = q.Where(r => r.Url.Contains(s, StringComparison.OrdinalIgnoreCase));
        }
        if (!string.IsNullOrWhiteSpace(statusFilter) && !statusFilter.Equals("All", StringComparison.OrdinalIgnoreCase))
        {
            q = q.Where(r => r.Filter.Equals(statusFilter, StringComparison.OrdinalIgnoreCase));
        }

        return (descending ? q.OrderByDescending(r => r.Url, StringComparer.Ordinal) : q.OrderBy(r => r.Url, StringComparer.Ordinal))
            .ThenBy(r => r.Id).Select(r => r.Row).ToList();
    }

    // ---- export (GAP-05) ----

    public async Task<TechnicalExportDto> PrepareExportAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, string scope,
        TechnicalFindingFilter findingFilter, string? search, string? statusFilter, bool descending, CancellationToken ct = default)
    {
        var canonicalScope = TechnicalExportScopes.All.FirstOrDefault(s => s.Equals(scope, StringComparison.OrdinalIgnoreCase))
                             ?? throw Invalid("scope", "Scope must be findings, indexability, canonicals or redirects.");
        await EnsureAuditAsync(organizationId, websiteId, crawlJobId, ct);

        if (canonicalScope == TechnicalExportScopes.Findings)
        {
            var evaluation = await _repo.GetLatestEvaluationAsync(organizationId, websiteId, crawlJobId, ct)
                             ?? throw new ConflictException("Run the technical evaluation for this audit before exporting.");
            var findings = await FilterFindingsAsync(organizationId, websiteId, evaluation, findingFilter, ct);
            return new TechnicalExportDto(FileName(canonicalScope, evaluation.CompletedAt), (stream, token) => WriteCsvAsync(stream,
                "Rule Code,Rule Name,Category,Severity,Affected Pages,Status,Evidence,Recommendation,Rule Version",
                findings.Select(f => string.Join(',', Cell(f.RuleCode), Cell(f.RuleName), Cell(f.Category), Cell(f.Severity), f.AffectedPages.ToString(),
                    Cell(f.Status), Cell(f.Evidence), Cell(f.Recommendation), Cell(f.RuleVersion))), token));
        }

        var rows = await BuildAnalysisRowsAsync(organizationId, websiteId, crawlJobId, canonicalScope, search, statusFilter, descending, ct);
        var (header, lines) = canonicalScope switch
        {
            TechnicalExportScopes.Indexability => ("Page URL,Indexability,Source,Evidence,Robots,Canonical,Status Code",
                rows.Cast<TechnicalIndexabilityRowDto>().Select(r => string.Join(',', Cell(r.Url), Cell(r.Indexability), Cell(r.Source), Cell(r.Evidence),
                    Cell(r.Robots), Cell(r.Canonical), r.StatusCode?.ToString() ?? string.Empty))),
            TechnicalExportScopes.Canonicals => ("Page URL,Canonical URL,Status,Issue",
                rows.Cast<TechnicalCanonicalRowDto>().Select(r => string.Join(',', Cell(r.Url), Cell(r.CanonicalUrl), Cell(r.Status), Cell(r.Issue)))),
            _ => ("Source URL,Target URL,Redirect Type,Hops,Status,Detail",
                rows.Cast<TechnicalRedirectRowDto>().Select(r => string.Join(',', Cell(r.SourceUrl), Cell(r.TargetUrl),
                    r.RedirectType?.ToString() ?? string.Empty, r.Hops.ToString(), Cell(r.Status), Cell(r.Detail))))
        };
        return new TechnicalExportDto(FileName(canonicalScope, _clock.UtcNow), (stream, token) => WriteCsvAsync(stream, header, lines, token));
    }

    private static string FileName(string scope, DateTimeOffset at) => $"technical-{scope}-{at:yyyyMMdd}.csv";

    private static async Task WriteCsvAsync(Stream stream, string header, IEnumerable<string> lines, CancellationToken token)
    {
        await using var w = new StreamWriter(stream, new UTF8Encoding(false), 4096, leaveOpen: true);
        await w.WriteLineAsync(header);
        foreach (var line in lines)
        {
            token.ThrowIfCancellationRequested();
            await w.WriteLineAsync(line);
        }
        await w.FlushAsync(token);
    }

    /// <summary>Text cells starting with = + - @ (or control characters) are prefixed so a spreadsheet never evaluates them as a formula.</summary>
    private static string Cell(string? value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;
        var s = "=+-@\t\r".IndexOf(value[0]) >= 0 ? "'" + value : value;
        return s.IndexOfAny(new[] { ',', '"', '\n', '\r' }) >= 0 ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
    }

    public async Task<IReadOnlyList<TechnicalRunDto>> ListRunsAsync(Guid organizationId, Guid websiteId, int take, CancellationToken ct = default)
    {
        await EnsureWebsiteAsync(organizationId, websiteId, ct);
        return (await _repo.ListLatestPerJobAsync(organizationId, websiteId, take, ct)).Select(ToRun).ToList();
    }

    public async Task<IReadOnlyList<TechnicalTrendPointDto>> GetTrendsAsync(Guid organizationId, Guid websiteId, int take, CancellationToken ct = default)
    {
        await EnsureWebsiteAsync(organizationId, websiteId, ct);
        var history = await _repo.ListLatestPerJobAsync(organizationId, websiteId, take, ct);
        return history.OrderBy(e => e.CompletedAt).Select(ToTrend).ToList();
    }

    // ---- analysis rows ----

    private static (string, Guid, object, string) IndexabilityRow(TechnicalPage p, TechnicalAuditContext audit)
    {
        var (key, source, evidence) = TechnicalAnalysis.Classify(p, audit);
        var row = new TechnicalIndexabilityRowDto(p.CrawlPageId, p.Url, key, source, evidence,
            string.IsNullOrWhiteSpace(p.RobotsMeta) ? p.XRobotsTag : p.RobotsMeta, p.CanonicalUrl, p.StatusCode);
        return (p.Url, p.CrawlPageId, row, key);
    }

    private static (string, Guid, object, string) CanonicalRow(TechnicalPage p, TechnicalAuditContext audit)
    {
        var (status, issue, _) = TechnicalAnalysis.EvaluateCanonical(p, audit);
        // The UI knows Valid / Invalid / Missing / Warning; "different page", "failing target" and "redirecting target" are warnings.
        var shown = status is TechnicalAnalysis.CanonicalValid or TechnicalAnalysis.CanonicalMissing or TechnicalAnalysis.CanonicalInvalid ? status : "Warning";
        return (p.Url, p.CrawlPageId, new TechnicalCanonicalRowDto(p.CrawlPageId, p.Url, p.CanonicalUrl, shown, issue), shown);
    }

    private static (string, Guid, object, string) RedirectRow(TechnicalPage p, TechnicalAuditContext audit, int maxHops)
    {
        var target = p.FinalUrl ?? p.RedirectChain.LastOrDefault();
        var hops = p.RedirectChain.Count > 0 ? p.RedirectChain.Count : 1;
        var path = new[] { p.Url }.Concat(p.RedirectChain).ToList();

        string status, detail;
        if (path.Distinct(StringComparer.Ordinal).Count() < path.Count) (status, detail) = ("Error", "Redirect loop");
        else if (p.StatusCode is >= 400 || (target is not null && audit.ByUrl.TryGetValue(target, out var t) && (t.CrawlStatus == 2 || t.StatusCode is >= 400)))
            (status, detail) = ("Error", "Redirect destination is broken");
        else if (hops > maxHops) (status, detail) = ("Warning", $"Redirect chain of {hops} hops");
        else if (HostOf(target) is { } th && HostOf(p.Url) is { } sh && !th.Equals(sh, StringComparison.OrdinalIgnoreCase))
            (status, detail) = ("Warning", "Destination is outside the crawl scope");
        else (status, detail) = ("Valid", "Single redirect");

        return (p.Url, p.CrawlPageId, new TechnicalRedirectRowDto(p.CrawlPageId, p.Url, target, null, hops, status, detail), status);
    }

    private static (string, Guid, object, string) RobotsRow(TechnicalPage p)
    {
        var blocked = TechnicalDirectives.HasNoindex(p.RobotsMeta) || TechnicalDirectives.HasNoindex(p.XRobotsTag);
        var status = blocked ? "Blocked" : "Allowed";
        return (p.Url, p.CrawlPageId, new TechnicalRobotsRowDto(p.CrawlPageId, p.Url, p.RobotsMeta, p.XRobotsTag, status), status);
    }

    private static (string, Guid, object, string) HeadersRow(TechnicalPage p)
    {
        var row = new TechnicalResponseHeaderRowDto(p.CrawlPageId, p.Url, p.FinalUrl, p.StatusCode, p.ContentType, p.ContentLength,
            p.Headers.TryGetValue("cache-control", out var cc) ? cc : null, p.ExtractionStatus);
        return (p.Url, p.CrawlPageId, row, p.StatusCode?.ToString() ?? string.Empty);
    }

    private static string? HostOf(string? url) => Uri.TryCreate(url, UriKind.Absolute, out var u) ? u.Host : null;

    // ---- helpers ----

    private async Task<(IReadOnlyList<TechnicalRuleDefinition> Defs, IReadOnlyDictionary<string, TechnicalRuleOverrideRow> Overrides)> LoadRulesAsync(
        Guid organizationId, CancellationToken ct)
    {
        var rows = await _repo.ListRuleDefinitionsAsync(ct);
        var overrides = (await _repo.ListOverridesAsync(organizationId, ct)).ToDictionary(o => o.RuleCode, StringComparer.Ordinal);

        var defs = rows.Select(r =>
        {
            overrides.TryGetValue(r.RuleCode, out var o);
            var severity = (SeoSeverity)(o?.Severity ?? r.DefaultSeverity);
            var configJson = o?.ConfigurationJson ?? r.ConfigurationJson;
            // GAP-05: an organization override never re-enables a superseded (duplicate) rule; only the definition decides.
            var enabled = SeoRuleOwnership.IsSuperseded(r.RuleCode) ? r.IsEnabled && (o?.IsEnabled ?? true) : o?.IsEnabled ?? r.IsEnabled;
            return new TechnicalRuleDefinition(r.RuleCode, r.RuleName, r.Category, severity, r.RuleVersion, enabled,
                ParseConfig(configJson), r.RecommendationTemplate, r.Description, (SeoSeverity)r.DefaultSeverity);
        }).ToList();
        return (defs, overrides);
    }

    private static IReadOnlyList<TechnicalRuleDefinition> SelectRules(IReadOnlyList<TechnicalRuleDefinition> defs, IReadOnlyList<string>? ruleCodes)
    {
        if (ruleCodes is null || ruleCodes.Count == 0) return defs;

        var wanted = ruleCodes.Select(c => c.Trim().ToUpperInvariant()).Distinct().ToList();
        var unknown = wanted.Where(c => defs.All(d => d.RuleCode != c)).ToList();
        if (unknown.Count > 0)
        {
            throw Invalid("ruleCodes", $"Unknown rule code(s): {string.Join(", ", unknown)}.");
        }
        return defs.Where(d => wanted.Contains(d.RuleCode)).ToList();
    }

    private static TechnicalRuleDefinition Find(IReadOnlyList<TechnicalRuleDefinition> defs, string ruleCode) =>
        defs.FirstOrDefault(d => d.RuleCode.Equals(ruleCode?.Trim(), StringComparison.OrdinalIgnoreCase))
        ?? throw new NotFoundException("Technical rule", ruleCode ?? string.Empty);

    private static TechnicalRuleDto ToDto(TechnicalRuleDefinition d, bool customized) =>
        new(d.RuleCode, d.RuleName, d.Category, d.Description, (d.DefaultSeverity ?? d.Severity).ToString(), d.Severity.ToString(),
            d.RuleVersion, d.IsEnabled, d.Configuration, d.Recommendation, customized);

    private static JsonElement? ParseConfig(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try { return JsonDocument.Parse(json).RootElement.Clone(); }
        catch (JsonException) { return null; }
    }

    /// <summary>Only documented keys are accepted so a stray value can never change rule behaviour silently.</summary>
    private static string? ValidateConfiguration(string ruleCode, JsonElement? configuration)
    {
        if (configuration is null || configuration.Value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined) return null;
        var cfg = configuration.Value;
        if (cfg.ValueKind != JsonValueKind.Object) throw Invalid("configuration", "Configuration must be a JSON object.");

        // GAP-35: each setting belongs to one rule; TECH-014 takes maxDepth.
        var allowed = ruleCode switch
        {
            "TECH-006" => new[] { "maxHops" },
            "TECH-014" => new[] { "maxDepth" },
            _ => Array.Empty<string>()
        };
        foreach (var p in cfg.EnumerateObject())
        {
            if (!allowed.Contains(p.Name, StringComparer.Ordinal))
            {
                throw Invalid("configuration", $"'{p.Name}' is not a supported setting for {ruleCode}.");
            }
        }
        if (cfg.TryGetProperty("maxHops", out var hops) && !(hops.ValueKind == JsonValueKind.Number && hops.TryGetInt32(out var n) && n is >= 1 and <= 10))
        {
            throw Invalid("configuration", "maxHops must be a whole number between 1 and 10.");
        }
        if (cfg.TryGetProperty("maxDepth", out var depth) && !(depth.ValueKind == JsonValueKind.Number && depth.TryGetInt32(out var d) && d is >= 1 and <= 20))
        {
            throw Invalid("configuration", "maxDepth must be a whole number between 1 and 20.");
        }
        return cfg.EnumerateObject().Any() ? cfg.GetRawText() : null;
    }

    private static TechnicalRuleResult ToRuleResult(TechnicalRuleOutcome o)
    {
        var affected = o.Findings.Select(f => f.Url).Distinct(StringComparer.Ordinal).Count();
        var first = o.Findings.FirstOrDefault();
        // "Resolved" = no open issue for the rule in this audit (the UI knows Open / Resolved / Ignored).
        return new TechnicalRuleResult(o.Rule.RuleCode, o.Rule.RuleName, o.Rule.RuleVersion, o.Rule.Category, o.Rule.Severity.ToString(), affected,
            affected == 0 ? "Resolved" : "Open", first is null ? null : $"{affected} page(s), e.g. {first.Url}: {first.Evidence}", o.Rule.Recommendation);
    }

    private static string RuleSetVersion(IReadOnlyList<TechnicalRuleDefinition> rules)
    {
        var text = string.Join(",", rules.OrderBy(r => r.RuleCode, StringComparer.Ordinal).Select(r => $"{r.RuleCode}@{r.RuleVersion}"));
        return "rs-" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..12].ToLowerInvariant();
    }

    private static TechnicalEvaluationResultDto ToResult(TechnicalEvaluationRow e, IReadOnlyList<string> failedRules, bool alreadyEvaluated) =>
        new(e.CrawlJobId, "Completed",
            alreadyEvaluated ? "An evaluation of this audit already exists; it was returned unchanged."
                : failedRules.Count > 0 ? $"Evaluation completed; {failedRules.Count} rule(s) could not be evaluated: {string.Join(", ", failedRules)}."
                : "Technical SEO evaluation completed.",
            e.RulesEvaluated, e.PagesAnalyzed, e.Errors + e.Warnings + e.Info, e.Errors, e.Warnings, e.Info, e.IndexabilityScore, failedRules,
            e.CompletedAt, alreadyEvaluated);

    private static TechnicalRunDto ToRun(TechnicalEvaluationRow e) =>
        new(e.CrawlJobId, e.StartedAt, e.CompletedAt, "Full site", e.PagesAnalyzed, e.Errors + e.Warnings + e.Info, "Completed");

    private static TechnicalTrendPointDto ToTrend(TechnicalEvaluationRow e) =>
        new(e.CrawlJobId, e.CompletedAt, e.Errors + e.Warnings + e.Info, e.Errors, e.Warnings, e.Info);

    /// <summary>Percentage change versus the previous evaluated audit; a metric with no (or zero) previous value is omitted.</summary>
    private static IReadOnlyDictionary<string, double>? Changes(TechnicalEvaluationRow cur, TechnicalEvaluationRow? prev)
    {
        if (prev is null) return null;
        var map = new Dictionary<string, double>();
        void Add(string key, int now, int before)
        {
            if (before != 0) map[key] = Math.Round(100.0 * (now - before) / before, 1);
        }
        Add("pagesAnalyzed", cur.PagesAnalyzed, prev.PagesAnalyzed);
        Add("errors", cur.Errors, prev.Errors);
        Add("warnings", cur.Warnings, prev.Warnings);
        Add("info", cur.Info, prev.Info);
        Add("indexabilityScore", cur.IndexabilityScore, prev.IndexabilityScore);
        return map.Count == 0 ? null : map;
    }

    private static TechnicalEvaluationResults ParseResults(TechnicalEvaluationRow e)
    {
        var empty = new TechnicalEvaluationResults(Array.Empty<TechnicalRuleResult>(), Array.Empty<TechnicalCategoryCountDto>(),
            Array.Empty<TechnicalIndexabilityCountDto>(), Array.Empty<string>());
        try
        {
            var r = JsonSerializer.Deserialize<TechnicalEvaluationResults>(e.ResultsJson, Json);
            return r is null ? empty : r with { FailedRules = r.FailedRules ?? Array.Empty<string>() };
        }
        catch (JsonException)
        {
            return empty;
        }
    }

    private static int SeverityRank(string severity) =>
        Enum.TryParse<SeoSeverity>(severity, true, out var s) ? (int)s : -1;

    private static Guid StableId(Guid evaluationId, string ruleCode) =>
        new(MD5.HashData(Encoding.UTF8.GetBytes($"{evaluationId:N}|{ruleCode}")));

    private async Task EnsureWebsiteAsync(Guid organizationId, Guid websiteId, CancellationToken ct) =>
        _ = await _websites.GetAsync(organizationId, websiteId, ct) ?? throw new NotFoundException("Website", websiteId);

    private async Task<CrawlJobRow> EnsureAuditAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct)
    {
        await EnsureWebsiteAsync(organizationId, websiteId, ct);
        var job = await _runs.GetDetailAsync(organizationId, crawlJobId, ct);
        if (job is null || job.WebsiteId != websiteId)
        {
            throw new NotFoundException("Audit", crawlJobId);
        }
        return job;
    }

    private static ValidationException Invalid(string field, string message) =>
        new(new Dictionary<string, string[]> { [field] = new[] { message } });
}
