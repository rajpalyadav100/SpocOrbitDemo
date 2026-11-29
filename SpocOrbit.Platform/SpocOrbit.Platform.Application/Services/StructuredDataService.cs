using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.AuditHistory;
using SpocOrbit.Platform.Application.Models.Crawl;
using SpocOrbit.Platform.Application.Models.StructuredData;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Application.Seo.StructuredData;
using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Domain.Exceptions;

namespace SpocOrbit.Platform.Application.Services;

/// <summary>
/// BE-ON-009: Structured Data detection and validation. Every call first proves the website belongs to the organization and the audit (crawl job) belongs to
/// that website (otherwise 404). A run is queued (one active run per audit) and executed by the worker page by page from the JSON-LD/Microdata captured in
/// <c>SEO_PageFacts.structured_data_json</c> (nothing is downloaded again): parse -> identify and normalize types -> validate against the versioned definitions
/// -> upsert entities (idempotent per page and entity key) and findings into <c>seo_findings</c> (deduplicated by fingerprint) -> store an immutable snapshot.
/// A page that fails is counted and skipped so the rest of the audit still completes; an unexpected run-level failure is retried up to
/// <see cref="StructuredDataOptions.MaxAttempts"/> times. Parsing status, validation status and rich-result eligibility are stored separately.
/// </summary>
public sealed class StructuredDataService : IStructuredDataService
{
    private const string Category = "Structured Data";
    private const string Disclaimer = "Rich-result eligibility is informational only. Valid structured data does not guarantee a rich result or any ranking change.";
    private const int FindingEvidenceChars = 1000;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly IStructuredDataRepository _repo;
    private readonly ICrawlRunRepository _runs;
    private readonly IWebsiteRepository _websites;
    private readonly StructuredDataOptions _options;
    private readonly IClock _clock;
    private readonly ILogger<StructuredDataService> _logger;
    private readonly IIssueStatusService _issueStatus;
    private readonly IAuditIssueRunStatusRepository _runStatuses;

    public StructuredDataService(IStructuredDataRepository repo, ICrawlRunRepository runs, IWebsiteRepository websites, StructuredDataOptions options, IClock clock,
        ILogger<StructuredDataService> logger, IAuditIssueRunStatusRepository runStatuses, IIssueStatusService issueStatus)
    {
        _issueStatus = issueStatus;
        _runStatuses = runStatuses;
        _repo = repo;
        _runs = runs;
        _websites = websites;
        _options = options;
        _clock = clock;
        _logger = logger;
    }

    // ---- run ----

    public async Task<StructuredDataRunResultDto> RunAsync(Guid organizationId, Guid websiteId, Guid auditId, CancellationToken ct = default)
    {
        var job = await EnsureAuditAsync(organizationId, websiteId, auditId, ct);
        if ((CrawlJobStatus)job.Status != CrawlJobStatus.Completed)
        {
            throw new ConflictException("Structured data analysis can only run for a completed audit.");
        }
        if (await _repo.CountPagesWithFactsAsync(organizationId, websiteId, auditId, ct) == 0)
        {
            throw new ConflictException("This audit has no extracted page facts. Run HTML extraction before analyzing structured data.");
        }

        var (id, created) = await _repo.TryEnqueueAsync(organizationId, websiteId, auditId, _clock.UtcNow, SchemaDefinitionCatalog.Version, StructuredDataRuleCatalog.Version, ct);
        if (created)
        {
            _logger.LogInformation("Structured data analysis {RunId} queued for crawl job {CrawlJobId} (website {WebsiteId})", id, auditId, websiteId);
            return new StructuredDataRunResultDto(auditId, id, "Pending", "Structured data analysis queued.", false);
        }

        var active = await _repo.GetActiveAsync(organizationId, websiteId, auditId, ct);
        return new StructuredDataRunResultDto(auditId, id, active?.Status ?? "Pending", "An analysis of this audit is already queued or running.", true);
    }

    public async Task<int> ProcessPendingAsync(TimeSpan lease, CancellationToken ct = default)
    {
        var now = _clock.UtcNow;
        var item = await _repo.ClaimNextAsync(now, now - lease, ct);
        if (item is null) return 0;

        await ExecuteAsync(item, ct);
        return 1;
    }

    private async Task ExecuteAsync(StructuredDataWorkItem item, CancellationToken ct)
    {
        var sw = Stopwatch.StartNew();
        try
        {
            var groups = new Dictionary<(string Rule, string Type), RuleGroup>();
            int pagesTotal = await _repo.CountPagesWithFactsAsync(item.OrganizationId, item.WebsiteId, item.CrawlJobId, ct);
            if (pagesTotal > _options.MaxPages)
            {
                _logger.LogWarning("Structured data analysis {RunId} rejected: crawl job {CrawlJobId} has more than {MaxPages} pages", item.Id, item.CrawlJobId, _options.MaxPages);
                await _repo.FailAsync(item.Id, "TOO_MANY_PAGES", _clock.UtcNow, ct);
                return;
            }

            int processed = 0, failed = 0, entities = 0;
            Guid? after = null;
            while (true)
            {
                ct.ThrowIfCancellationRequested();
                var batch = await _repo.LoadFactsBatchAsync(item.OrganizationId, item.WebsiteId, item.CrawlJobId, after, Math.Max(1, _options.FactsBatchSize), ct);
                if (batch.Count == 0) break;

                foreach (var page in batch)
                {
                    var pageWatch = Stopwatch.StartNew();
                    try
                    {
                        var count = await ProcessPageAsync(item, page, groups, ct);
                        entities += count;
                        processed++;
                        _logger.LogDebug("Structured data page {PageId} of crawl job {CrawlJobId}: {Entities} entity(ies) in {ElapsedMs} ms", page.CrawlPageId, item.CrawlJobId, count, pageWatch.ElapsedMilliseconds);
                    }
                    catch (OperationCanceledException)
                    {
                        throw;
                    }
                    catch (Exception ex)
                    {
                        // One page never stops the audit: count it and continue with partial results.
                        failed++;
                        _logger.LogError(ex, "Structured data processing failed for page {PageId} of crawl job {CrawlJobId} (website {WebsiteId})", page.CrawlPageId, item.CrawlJobId, item.WebsiteId);
                    }
                }

                after = batch[^1].CrawlPageId;
                await _repo.UpdateProgressAsync(item.Id, "Processing", pagesTotal, processed + failed, failed, entities, _clock.UtcNow, ct);
                if (batch.Count < Math.Max(1, _options.FactsBatchSize)) break;
            }

            var rules = groups.Values.OrderBy(g => g.Rule.Code).ThenBy(g => g.Type, StringComparer.Ordinal).Select(g => g.ToResult(_options.MaxAffectedPerRule)).ToList();
            var results = new StructuredDataResults(rules, processed, failed, entities);
            var issues = rules.Sum(r => r.Occurrences);
            await _repo.CompleteAsync(item.Id, failed > 0 ? "CompletedWithErrors" : "Completed", issues, JsonSerializer.Serialize(results, Json), _clock.UtcNow, ct);

            _logger.LogInformation(
                "Structured data analysis {RunId} for crawl job {CrawlJobId} (website {WebsiteId}) {Status}: {Pages} page(s), {Entities} entity(ies), {Issues} issue(s), {Failed} failed page(s) in {ElapsedMs} ms (attempt {Attempt})",
                item.Id, item.CrawlJobId, item.WebsiteId, failed > 0 ? "CompletedWithErrors" : "Completed", processed, entities, issues, failed, sw.ElapsedMilliseconds, item.AttemptCount);
        }
        catch (OperationCanceledException)
        {
            throw; // shutdown: the run stays Running and is re-claimed after its lease expires
        }
        catch (Exception ex)
        {
            await HandleRunFailureAsync(item, ex);
        }
    }

    private async Task HandleRunFailureAsync(StructuredDataWorkItem item, Exception ex)
    {
        var retry = item.AttemptCount < Math.Max(1, _options.MaxAttempts);
        _logger.LogError(ex, "Structured data analysis {RunId} failed for crawl job {CrawlJobId} on attempt {Attempt} of {MaxAttempts}; {Outcome}",
            item.Id, item.CrawlJobId, item.AttemptCount, _options.MaxAttempts, retry ? "it will be retried" : "giving up");
        try
        {
            if (retry) await _repo.RequeueAsync(item.Id, "TRANSIENT_FAILURE", CancellationToken.None);
            else await _repo.FailAsync(item.Id, "ANALYSIS_FAILED", _clock.UtcNow, CancellationToken.None);
        }
        catch (Exception inner)
        {
            _logger.LogError(inner, "Could not update structured data analysis {RunId} after a failure", item.Id);
        }
    }

    /// <summary>Parses, validates and stores one page. Returns the number of entities found.</summary>
    private async Task<int> ProcessPageAsync(StructuredDataWorkItem item, StructuredDataFactsRow page, Dictionary<(string Rule, string Type), RuleGroup> groups, CancellationToken ct)
    {
        var blocks = ReadBlocks(page.StructuredDataJson);
        if (blocks.Count == 0) return 0;

        var entities = new List<ParsedEntity>();
        for (var i = 0; i < blocks.Count && i < _options.MaxBlocksPerPage; i++)
        {
            var node = blocks[i];
            var format = node is JsonObject o && o["format"] is JsonValue f && f.TryGetValue<string>(out var s) ? s : null;
            IReadOnlyList<ParsedEntity> parsed = format switch
            {
                "json-ld" => JsonLdParser.Parse(node!, i, _options),
                "microdata" => MicrodataParser.Parse(node!, i, _options),
                _ => Array.Empty<ParsedEntity>()
            };
            entities.AddRange(parsed);
        }
        if (blocks.Count > _options.MaxBlocksPerPage)
        {
            entities.Add(new ParsedEntity(StructuredDataFormats.JsonLd, SdHash.EntityKey(StructuredDataFormats.JsonLd, _options.MaxBlocksPerPage, 0, "limit"), null, null,
                StructuredDataTypeSupport.Unknown, null, null, null, null, StructuredDataParsingStatus.Failed,
                new[] { new ParseIssue(ParseIssueCodes.LimitExceeded, $"The page has more than {_options.MaxBlocksPerPage} structured-data blocks; the rest were skipped.") },
                SdHash.Hex("block-limit")));
        }
        if (entities.Count > _options.MaxEntitiesPerPage) entities = entities.Take(_options.MaxEntitiesPerPage).ToList();
        if (entities.Count == 0) return 0;

        var now = _clock.UtcNow;
        var evaluations = entities.Select(StructuredDataEvaluator.Evaluate).ToList();

        // Page-level rules (duplicates, conflicting definitions) are attached to the entity they concern.
        var pageFindings = StructuredDataEvaluator.EvaluatePage(entities).GroupBy(p => p.EntityKey).ToDictionary(g => g.Key, g => g.Select(p => p.Finding).ToList());

        var upserts = new List<StructuredDataEntityUpsert>();
        var allFindings = new List<List<EntityFinding>>();
        for (var i = 0; i < entities.Count; i++)
        {
            var e = entities[i];
            var ev = evaluations[i];
            var findings = ev.Findings.ToList();
            if (pageFindings.TryGetValue(e.EntityKey, out var extra)) findings.AddRange(extra);
            allFindings.Add(findings);

            var validation = ev.Validation;
            if (findings.Any(f => f.RuleCode is "SD-005" or "SD-009") && validation < StructuredDataValidationStatus.Warning && validation != StructuredDataValidationStatus.NotValidated)
                validation = StructuredDataValidationStatus.Warning;

            upserts.Add(new StructuredDataEntityUpsert(page.CrawlPageId, page.Url, e.SourceFormat, e.EntityKey, e.SchemaType, e.OriginalType, (int)e.TypeSupport, Trim(e.Name, 500),
                Trim(e.EntityId, 1000), e.Raw, e.Data?.ToJsonString(), (int)e.Parsing, (int)validation, (int)ev.RichResult, SchemaDefinitionCatalog.Source,
                SchemaDefinitionCatalog.Version, JsonSerializer.Serialize(e.Issues, Json), JsonSerializer.Serialize(ev.Errors, Json), JsonSerializer.Serialize(ev.Warnings, Json),
                JsonSerializer.Serialize(ev.Properties, Json),
                JsonSerializer.Serialize(findings.Select(f => new { f.RuleCode, f.Property, f.Message, f.Evidence, f.Recommendation }), Json), findings.Count, e.ContentHash));
        }

        var ids = await _repo.UpsertEntitiesAsync(item.OrganizationId, item.WebsiteId, item.CrawlJobId, upserts, now, ct);

        for (var i = 0; i < entities.Count; i++)
        {
            var e = entities[i];
            ids.TryGetValue(e.EntityKey, out var entityId);
            foreach (var f in allFindings[i])
            {
                var rule = StructuredDataRuleCatalog.Find(f.RuleCode)!;
                await _repo.UpsertFindingAsync(item.OrganizationId, item.WebsiteId, item.CrawlJobId, rule.Code, StructuredDataRuleCatalog.Version, (int)SeoCategory.StructuredData,
                    (int)rule.Severity, page.Url, Trim($"{f.Message}{(f.Evidence is null ? string.Empty : " | " + f.Evidence)}", FindingEvidenceChars), rule.Name,
                    Fingerprint(rule.Code, page.Url, e.SchemaType, f.Property, e.EntityKey), ct);

                var type = f.SchemaType;
                if (!groups.TryGetValue((rule.Code, type), out var group)) groups[(rule.Code, type)] = group = new RuleGroup(rule, type);
                group.Add(page.CrawlPageId, new StructuredDataAffected(page.CrawlPageId, page.Url, entityId == Guid.Empty ? null : entityId, f.Property, f.Message, f.Evidence));
            }
        }
        return entities.Count;
    }

    private static List<JsonNode?> ReadBlocks(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new List<JsonNode?>();
        try
        {
            return JsonNode.Parse(json) is JsonArray array ? array.ToList() : new List<JsonNode?>();
        }
        catch (JsonException)
        {
            return new List<JsonNode?>();
        }
    }

    internal static string Fingerprint(string ruleCode, string url, string? schemaType, string? property, string entityKey) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"sd|{ruleCode}|{url}|{schemaType}|{property}|{entityKey}")));

    private sealed class RuleGroup
    {
        private readonly HashSet<Guid> _pages = new();
        private readonly List<StructuredDataAffected> _affected = new();
        private int _occurrences;

        public RuleGroup(StructuredDataRuleDef rule, string type)
        {
            Rule = rule;
            Type = type;
        }

        public StructuredDataRuleDef Rule { get; }
        public string Type { get; }

        public void Add(Guid pageId, StructuredDataAffected a)
        {
            _pages.Add(pageId);
            _occurrences++;
            _affected.Add(a);
        }

        public StructuredDataRuleResult ToResult(int maxAffected) =>
            new(Rule.Code, Rule.Name, Type, Category, Rule.Severity.ToString(), StructuredDataRuleCatalog.Version, Rule.Description, Rule.Recommendation, _pages.Count, _occurrences,
                _affected.Take(Math.Max(1, maxAffected)).ToList());
    }

    // ---- reads ----

    public async Task<StructuredDataSummaryDto> GetSummaryAsync(Guid organizationId, Guid websiteId, Guid auditId, CancellationToken ct = default)
    {
        await EnsureAuditAsync(organizationId, websiteId, auditId, ct);
        var snap = await LoadSnapshotAsync(organizationId, websiteId, auditId, ct);
        var s = await _repo.GetSummaryAsync(organizationId, websiteId, auditId, ct);

        if (snap is null)
        {
            var active = await _repo.GetActiveAsync(organizationId, websiteId, auditId, ct);
            return new StructuredDataSummaryDto(websiteId, auditId, active?.Status ?? "NotEvaluated", null, null, null, s.PagesAnalyzed, 0, s.PagesAnalyzed, 0, 0, 0, 0, 0, 0,
                Array.Empty<StructuredDataDistributionItemDto>(), Array.Empty<StructuredDataDistributionItemDto>(), Array.Empty<StructuredDataSourceDto>(),
                Array.Empty<StructuredDataInsightDto>(), 0, Disclaimer);
        }

        var (row, results) = snap.Value;
        var types = (await _repo.ListSchemaTypeCountsAsync(organizationId, websiteId, auditId, ct)).Select(t => new StructuredDataDistributionItemDto(t.Key, t.Key, t.Count)).ToList();
        var sources = (await _repo.ListSourceCountsAsync(organizationId, websiteId, auditId, ct)).Select(t => new StructuredDataSourceDto(t.Key, t.Extra ?? string.Empty, t.Count)).ToList();
        var validation = new List<StructuredDataDistributionItemDto>
        {
            new("Valid", "Valid", s.ValidEntities), new("Invalid", "Invalid", s.InvalidEntities), new("Warning", "Warning", s.WarningEntities),
            new("NotValidated", "Not validated", s.NotValidatedEntities)
        };
        var issues = results.Rules.Sum(r => r.Occurrences);
        var without = Math.Max(0, s.PagesAnalyzed - s.PagesWithStructuredData);

        var insights = new List<StructuredDataInsightDto>();
        if (s.PagesAnalyzed > 0) insights.Add(new("info", $"{s.PagesWithStructuredData} of {s.PagesAnalyzed} analyzed page(s) contain structured data."));
        if (s.InvalidEntities > 0) insights.Add(new("warning", $"{s.InvalidEntities} entity(ies) have validation errors."));
        if (s.WarningEntities > 0) insights.Add(new("info", $"{s.WarningEntities} entity(ies) have missing recommended or required properties."));
        if (s.NotValidatedEntities > 0) insights.Add(new("info", $"{s.NotValidatedEntities} entity(ies) were not validated (unsupported type or unreadable markup)."));
        if (without > 0) insights.Add(new("info", $"{without} page(s) have no structured data."));

        return new StructuredDataSummaryDto(websiteId, auditId, row.Status, row.CompletedAt, row.ValidatorVersion, row.RuleSetVersion, s.PagesAnalyzed, s.PagesWithStructuredData, without,
            s.TotalEntities, s.ValidEntities, s.InvalidEntities, s.WarningEntities, s.NotValidatedEntities, issues, types, validation, sources, insights, results.FailedPages, Disclaimer);
    }

    public async Task<PagedResult<StructuredDataIssueDto>> ListIssuesAsync(Guid organizationId, Guid websiteId, Guid auditId, StructuredDataIssueFilter filter, int page, int pageSize,
        CancellationToken ct = default)
    {
        await EnsureAuditAsync(organizationId, websiteId, auditId, ct);
        var req = new PageRequest { Page = page, PageSize = pageSize };
        var snap = await LoadSnapshotAsync(organizationId, websiteId, auditId, ct);
        if (snap is null) return new PagedResult<StructuredDataIssueDto>(Array.Empty<StructuredDataIssueDto>(), req.Page, req.PageSize, 0);

        var all = FilterAndSort(await BuildIssuesAsync(organizationId, websiteId, auditId, snap.Value, ct), filter, snap.Value.Results);
        return new PagedResult<StructuredDataIssueDto>(all.Skip(req.Offset).Take(req.PageSize).ToList(), req.Page, req.PageSize, all.Count);
    }

    public async Task<StructuredDataIssueDetailDto> GetIssueAsync(Guid organizationId, Guid websiteId, Guid auditId, Guid issueId, CancellationToken ct = default)
    {
        await EnsureAuditAsync(organizationId, websiteId, auditId, ct);
        var (row, _, rule) = await FindIssueAsync(organizationId, websiteId, auditId, issueId, ct);
        var dates = (await _repo.ListFindingDatesAsync(organizationId, websiteId, ct)).FirstOrDefault(d => d.RuleCode == rule.RuleCode);
        var statuses = await StatusMapAsync(organizationId, websiteId, ct);
        var issue = ToIssue(rule, auditId, row, dates, statuses, await RunStatusMapAsync(organizationId, websiteId, auditId, ct));
        var affected = rule.Affected.Take(Math.Max(1, _options.DetailAffectedLimit)).Select(a => new StructuredDataAffectedDto(a.CrawlPageId, a.Url, a.EntityId, a.Property, a.Message, a.Evidence)).ToList();

        var history = new List<StructuredDataIssueHistoryDto>();
        var audits = await _repo.ListLatestPerAuditAsync(organizationId, websiteId, 6, ct);
        // GAP-10: each audit shows its own per-run status (a Fixed or IgnoredThisRun of one audit does not carry into the next).
        var runStatuses = (await _runStatuses.ListForAuditsAsync(organizationId, websiteId, AuditIssueModules.StructuredData,
                audits.Select(a => a.CrawlJobId).Distinct().ToList(), ct))
            .Where(s => s.RuleCode == rule.RuleCode).GroupBy(s => s.AuditId).ToDictionary(g => g.Key, g => g.First().Status);
        foreach (var e in audits)
        {
            var r = ParseResults(e).Rules.FirstOrDefault(x => x.RuleCode == rule.RuleCode && x.SchemaType == rule.SchemaType);
            if (r is null || e.CompletedAt is null) continue;
            history.Add(new StructuredDataIssueHistoryDto(e.CrawlJobId, e.CompletedAt.Value, r.AffectedPages,
                runStatuses.GetValueOrDefault(e.CrawlJobId) ?? StructuredDataIssueStatuses.Open));
        }

        return new StructuredDataIssueDetailDto(issue, auditId, rule.Description, rule.Recommendation, SchemaDefinitionCatalog.Source, row.ValidatorVersion, rule.Occurrences, affected,
            affected.FirstOrDefault()?.Evidence, row.CompletedAt, history.OrderByDescending(h => h.EvaluatedAt).ToList());
    }

    public async Task<StructuredDataStatusUpdateDto> UpdateIssueStatusAsync(Guid organizationId, Guid userId, Guid websiteId, Guid auditId, Guid issueId, string status,
        CancellationToken ct = default)
    {
        await EnsureAuditAsync(organizationId, websiteId, auditId, ct);

        // GAP-18: Open/InReview/Accepted/Ignored/Fixed are the unified issue status, applied to the rule's findings across the website (rule-wide scope kept
        // on purpose). GAP-10: IgnoredThisRun stays a per-audit overlay outside the unified status. Resolved only follows a passed verification.
        var overlay = string.Equals(status, StructuredDataIssueStatuses.IgnoredThisRun, StringComparison.OrdinalIgnoreCase);
        var name = overlay ? StructuredDataIssueStatuses.IgnoredThisRun
            : IssueStatuses.Normalize(status) ?? throw Invalid("status", "Status must be Open, InReview, Accepted, Ignored, Fixed or IgnoredThisRun. Resolved is set only after a passed verification.");

        var (_, _, rule) = await FindIssueAsync(organizationId, websiteId, auditId, issueId, ct);
        int changed;
        if (overlay)
        {
            var website = (await StatusMapAsync(organizationId, websiteId, ct)).GetValueOrDefault(rule.RuleCode);
            if (website is { IgnoredCount: > 0, OpenCount: 0 }) throw new ConflictException("This rule is ignored for the website. Reopen it first.");
            await _runStatuses.UpsertAsync(organizationId, websiteId, auditId, AuditIssueModules.StructuredData, rule.RuleCode, name, ct);
            changed = 0; // no finding changes: the overlay belongs to this audit
        }
        else
        {
            var change = await _issueStatus.SetIssueStatusAsync(organizationId, userId, websiteId, IssueStatusTarget.ForRule(rule.RuleCode), name, ct);
            // A website-wide status supersedes this audit's overlay (including a pre-GAP-18 per-audit Fixed), so the tab shows what was just set.
            await _runStatuses.DeleteAsync(organizationId, websiteId, auditId, AuditIssueModules.StructuredData, rule.RuleCode, ct);
            changed = change.Findings;
        }

        // Structured, PII-free audit trail of the change (the actor is the authenticated caller of this organization's request).
        _logger.LogInformation("Structured data issue {RuleCode} set to {Status} for website {WebsiteId} ({Findings} finding(s)) in organization {OrganizationId}",
            rule.RuleCode, name, websiteId, changed, organizationId);
        return new StructuredDataStatusUpdateDto(issueId, rule.RuleCode, name, changed);
    }

    public async Task<PagedResult<StructuredDataPageDto>> ListPagesAsync(Guid organizationId, Guid websiteId, Guid auditId, StructuredDataPageFilter filter, int page, int pageSize,
        CancellationToken ct = default)
    {
        await EnsureAuditAsync(organizationId, websiteId, auditId, ct);
        var req = new PageRequest { Page = page, PageSize = pageSize };
        var result = await _repo.ListPagesAsync(organizationId, websiteId, auditId, filter, req.Offset, req.PageSize, ct);
        var items = result.Items.Select(r => new StructuredDataPageDto(r.CrawlPageId, r.Url, r.EntityCount, SplitTypes(r.SchemaTypes), Name(r.ParsingStatus, StructuredDataValidation.ParsingStatuses),
            Name(r.ValidationStatus, StructuredDataValidation.ValidationStatuses), r.IssueCount, r.LastCrawledAt)).ToList();
        return new PagedResult<StructuredDataPageDto>(items, req.Page, req.PageSize, result.TotalCount);
    }

    public async Task<PagedResult<StructuredDataEntityDto>> ListEntitiesAsync(Guid organizationId, Guid websiteId, Guid auditId, StructuredDataEntityFilter filter, int page, int pageSize,
        CancellationToken ct = default)
    {
        await EnsureAuditAsync(organizationId, websiteId, auditId, ct);
        var req = new PageRequest { Page = page, PageSize = pageSize };
        var result = await _repo.ListEntitiesAsync(organizationId, websiteId, auditId, filter, req.Offset, req.PageSize, ct);
        return new PagedResult<StructuredDataEntityDto>(result.Items.Select(ToEntityDto).ToList(), req.Page, req.PageSize, result.TotalCount);
    }

    public async Task<StructuredDataEntityDetailDto> GetEntityAsync(Guid organizationId, Guid websiteId, Guid auditId, Guid entityId, CancellationToken ct = default)
    {
        await EnsureAuditAsync(organizationId, websiteId, auditId, ct);
        var row = await _repo.GetEntityAsync(organizationId, websiteId, auditId, entityId, ct) ?? throw new NotFoundException("Structured data entity", entityId);
        var run = await _repo.GetLatestCompletedAsync(organizationId, websiteId, auditId, ct);

        JsonNode? normalized = null;
        if (!string.IsNullOrWhiteSpace(row.NormalizedData))
        {
            try { normalized = JsonNode.Parse(row.NormalizedData); } catch (JsonException) { normalized = null; }
        }

        var support = ((StructuredDataTypeSupport)Math.Clamp(row.TypeSupport, 0, 2)).ToString();
        return new StructuredDataEntityDetailDto(ToEntityDto(row), auditId, row.OriginalType, support, row.EntityIdentifier, normalized, row.RawData,
            ReadList<StructuredDataParseIssueDto>(row.ParseIssues), ReadList<StructuredDataPropertyDto>(row.PropertyResults), ReadList<string>(row.ValidationErrors),
            ReadList<string>(row.ValidationWarnings), row.ValidationSource, Disclaimer, new StructuredDataAuditRunDto(auditId, run?.CompletedAt, run?.RuleSetVersion));
    }

    // ---- export (GAP-07) ----

    /// <summary>Entity rows read per repository call while streaming; the same SQL, filters and order as the entity list, never one whole dataset in memory.</summary>
    private const int ExportBatch = 500;

    public async Task<StructuredDataExportDto> PrepareExportAsync(Guid organizationId, Guid websiteId, Guid auditId, string scope, StructuredDataIssueFilter issueFilter,
        StructuredDataEntityFilter entityFilter, CancellationToken ct = default)
    {
        var canonicalScope = StructuredDataExportScopes.All.FirstOrDefault(s => s.Equals(scope, StringComparison.OrdinalIgnoreCase))
                             ?? throw Invalid("scope", "Scope must be issues or entities.");
        await EnsureAuditAsync(organizationId, websiteId, auditId, ct);

        if (canonicalScope == StructuredDataExportScopes.Issues)
        {
            var snap = await LoadSnapshotAsync(organizationId, websiteId, auditId, ct)
                       ?? throw new ConflictException("Run the structured data analysis for this audit before exporting.");
            var issues = FilterAndSort(await BuildIssuesAsync(organizationId, websiteId, auditId, snap, ct), issueFilter, snap.Results);
            return new StructuredDataExportDto(FileName(canonicalScope, snap.Row.CompletedAt ?? _clock.UtcNow), (stream, token) => WriteCsvAsync(stream,
                "Rule Code,Rule Name,Schema Type,Category,Severity,Affected Pages,Occurrences,Status,Example Evidence,Recommendation,First Detected,Last Detected,Rule Version,Validator Version",
                ToAsync(issues.Select(i => string.Join(',', Cell(i.RuleCode), Cell(i.RuleName), Cell(i.SchemaType), Cell(i.Category), Cell(i.Severity), i.AffectedPages.ToString(),
                    i.Occurrences.ToString(), Cell(i.Status), Cell(i.ExampleEvidence), Cell(i.Recommendation), Cell(i.FirstDetectedAt?.ToString("O")),
                    Cell(i.LastDetectedAt?.ToString("O")), Cell(i.RuleVersion), Cell(i.ValidatorVersion)))), token));
        }

        return new StructuredDataExportDto(FileName(canonicalScope, _clock.UtcNow), (stream, token) => WriteCsvAsync(stream,
            "Page URL,Schema Type,Entity Name,Source Format,Parsing Status,Validation Status,Rich Result Eligibility,Issues,Validator Version,Detected At",
            EntityLinesAsync(organizationId, websiteId, auditId, entityFilter, token), token));
    }

    /// <summary>Offset batches over the entity list query (ordered by the sort key, then id, so batches never overlap).</summary>
    private async IAsyncEnumerable<string> EntityLinesAsync(Guid organizationId, Guid websiteId, Guid auditId, StructuredDataEntityFilter filter,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct)
    {
        for (var offset = 0; ; offset += ExportBatch)
        {
            var batch = await _repo.ListEntitiesAsync(organizationId, websiteId, auditId, filter, offset, ExportBatch, ct);
            foreach (var e in batch.Items.Select(ToEntityDto))
            {
                yield return string.Join(',', Cell(e.PageUrl), Cell(e.SchemaType), Cell(e.EntityName), Cell(e.SourceFormat), Cell(e.ParsingStatus), Cell(e.ValidationStatus),
                    Cell(e.RichResultEligibility), e.IssueCount.ToString(), Cell(e.ValidatorVersion), Cell(e.DetectedAt.ToString("O")));
            }
            if (batch.Items.Count < ExportBatch) yield break;
        }
    }

    private static async IAsyncEnumerable<string> ToAsync(IEnumerable<string> lines)
    {
        foreach (var line in lines) yield return line;
        await Task.CompletedTask;
    }

    private static string FileName(string scope, DateTimeOffset at) => $"structured-data-{scope}-{at:yyyyMMdd}.csv";

    private static async Task WriteCsvAsync(Stream stream, string header, IAsyncEnumerable<string> lines, CancellationToken token)
    {
        await using var w = new StreamWriter(stream, new UTF8Encoding(false), 4096, leaveOpen: true);
        await w.WriteLineAsync(header);
        await foreach (var line in lines.WithCancellation(token))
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

    // ---- mapping and helpers ----

    private static StructuredDataEntityDto ToEntityDto(StructuredDataEntityRow r) =>
        new(r.Id, r.CrawlPageId, r.PageUrl, r.SchemaType, r.EntityName, r.SourceFormat, Name(r.ParsingStatus, StructuredDataValidation.ParsingStatuses),
            Name(r.ValidationStatus, StructuredDataValidation.ValidationStatuses), ((StructuredDataRichResult)Math.Clamp(r.RichResultStatus, 0, 3)).ToString(), r.ValidatorVersion, r.DetectedAt, r.IssueCount);

    private static string Name(int value, string[] ordered) => value >= 0 && value < ordered.Length ? ordered[value] : "Unknown";

    private static IReadOnlyList<string> SplitTypes(string? types) =>
        string.IsNullOrWhiteSpace(types) ? Array.Empty<string>() : types.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct().OrderBy(t => t, StringComparer.Ordinal).ToList();

    private static IReadOnlyList<T> ReadList<T>(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return Array.Empty<T>();
        try { return JsonSerializer.Deserialize<List<T>>(json, Json) ?? new List<T>(); }
        catch (JsonException) { return Array.Empty<T>(); }
    }

    private async Task<IReadOnlyDictionary<string, StructuredDataRuleStatusRow>> StatusMapAsync(Guid organizationId, Guid websiteId, CancellationToken ct) =>
        (await _repo.ListRuleStatusesAsync(organizationId, websiteId, ct)).GroupBy(s => s.RuleCode).ToDictionary(g => g.Key, g => g.First());

    /// <summary>GAP-10: per-audit statuses (IgnoredThisRun/Fixed) of this audit's rules, keyed by rule code.</summary>
    private async Task<IReadOnlyDictionary<string, string>> RunStatusMapAsync(Guid organizationId, Guid websiteId, Guid auditId, CancellationToken ct) =>
        (await _runStatuses.ListForAuditsAsync(organizationId, websiteId, AuditIssueModules.StructuredData, new[] { auditId }, ct))
        .GroupBy(s => s.RuleCode).ToDictionary(g => g.Key, g => g.First().Status);

    /// <summary>Ignored when every persisted finding of the rule is ignored (website-wide); then the per-audit overlay (GAP-10: IgnoredThisRun, or a
    /// pre-GAP-18 Fixed); then (GAP-18) the shared lifecycle status (InReview, Accepted, Fixed); otherwise Open.</summary>
    private static string IssueStatus(string ruleCode, IReadOnlyDictionary<string, StructuredDataRuleStatusRow> statuses, IReadOnlyDictionary<string, string> runStatuses)
    {
        var s = statuses.GetValueOrDefault(ruleCode);
        return IssueStatuses.ForRule(s is { IgnoredCount: > 0, OpenCount: 0 }, s?.ReviewStatus, runStatuses.GetValueOrDefault(ruleCode));
    }

    private async Task<IReadOnlyList<StructuredDataIssueDto>> BuildIssuesAsync(Guid organizationId, Guid websiteId, Guid auditId,
        (StructuredDataRunRow Row, StructuredDataResults Results) snap, CancellationToken ct)
    {
        var dates = (await _repo.ListFindingDatesAsync(organizationId, websiteId, ct)).GroupBy(d => d.RuleCode).ToDictionary(g => g.Key, g => g.First());
        var statuses = await StatusMapAsync(organizationId, websiteId, ct);
        var runStatuses = await RunStatusMapAsync(organizationId, websiteId, auditId, ct);
        return snap.Results.Rules.Select(r => ToIssue(r, auditId, snap.Row, dates.GetValueOrDefault(r.RuleCode), statuses, runStatuses)).ToList();
    }

    private static StructuredDataIssueDto ToIssue(StructuredDataRuleResult r, Guid auditId, StructuredDataRunRow row, StructuredDataFindingDateRow? dates,
        IReadOnlyDictionary<string, StructuredDataRuleStatusRow> statuses, IReadOnlyDictionary<string, string> runStatuses)
    {
        var first = r.Affected.FirstOrDefault();
        var firstDetected = dates is null ? row.CompletedAt : (row.CompletedAt is { } c && c < dates.FirstSeenAt ? c : dates.FirstSeenAt);
        return new StructuredDataIssueDto(StableId(auditId, r.RuleCode, r.SchemaType), r.RuleCode, r.RuleName, r.SchemaType, r.Category, r.Severity, r.RuleVersion, row.ValidatorVersion,
            r.AffectedPages, r.Occurrences, IssueStatus(r.RuleCode, statuses, runStatuses), first is null ? null : $"{first.Url}: {first.Message}", r.Recommendation, firstDetected, row.CompletedAt);
    }

    private static IReadOnlyList<StructuredDataIssueDto> FilterAndSort(IReadOnlyList<StructuredDataIssueDto> issues, StructuredDataIssueFilter f, StructuredDataResults results)
    {
        var q = issues.AsEnumerable();
        if (!string.IsNullOrWhiteSpace(f.Search))
        {
            var s = f.Search.Trim();
            q = q.Where(i => i.RuleCode.Contains(s, StringComparison.OrdinalIgnoreCase) || i.RuleName.Contains(s, StringComparison.OrdinalIgnoreCase)
                             || i.SchemaType.Contains(s, StringComparison.OrdinalIgnoreCase) || (i.ExampleEvidence?.Contains(s, StringComparison.OrdinalIgnoreCase) ?? false));
        }
        if (!IsAll(f.Severity)) q = q.Where(i => string.Equals(i.Severity, f.Severity, StringComparison.OrdinalIgnoreCase));
        if (!IsAll(f.Status)) q = q.Where(i => string.Equals(i.Status, f.Status, StringComparison.OrdinalIgnoreCase));
        if (!IsAll(f.SchemaType)) q = q.Where(i => string.Equals(i.SchemaType, f.SchemaType, StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(f.RuleCode)) q = q.Where(i => string.Equals(i.RuleCode, f.RuleCode.Trim(), StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(f.PageUrl))
        {
            var url = f.PageUrl.Trim();
            q = q.Where(i => results.Rules.Any(r => r.RuleCode == i.RuleCode && r.SchemaType == i.SchemaType && r.Affected.Any(a => a.Url.Contains(url, StringComparison.OrdinalIgnoreCase))));
        }

        var desc = f.Descending;
        var ordered = f.SortBy?.ToLowerInvariant() switch
        {
            "rulecode" => desc ? q.OrderByDescending(i => i.RuleCode, StringComparer.Ordinal) : q.OrderBy(i => i.RuleCode, StringComparer.Ordinal),
            "schematype" => desc ? q.OrderByDescending(i => i.SchemaType, StringComparer.OrdinalIgnoreCase) : q.OrderBy(i => i.SchemaType, StringComparer.OrdinalIgnoreCase),
            "status" => desc ? q.OrderByDescending(i => i.Status, StringComparer.OrdinalIgnoreCase) : q.OrderBy(i => i.Status, StringComparer.OrdinalIgnoreCase),
            "affectedpages" => desc ? q.OrderByDescending(i => i.AffectedPages) : q.OrderBy(i => i.AffectedPages),
            "severity" => desc ? q.OrderByDescending(i => SeverityRank(i.Severity)) : q.OrderBy(i => SeverityRank(i.Severity)),
            _ => q.OrderByDescending(i => SeverityRank(i.Severity)).ThenByDescending(i => i.Occurrences)
        };
        return ordered.ThenBy(i => i.RuleCode, StringComparer.Ordinal).ThenBy(i => i.SchemaType, StringComparer.Ordinal).ToList();
    }

    private async Task<(StructuredDataRunRow Row, StructuredDataResults Results, StructuredDataRuleResult Rule)> FindIssueAsync(Guid organizationId, Guid websiteId, Guid auditId,
        Guid issueId, CancellationToken ct)
    {
        var snap = await LoadSnapshotAsync(organizationId, websiteId, auditId, ct) ?? throw new NotFoundException("Structured data issue", issueId);
        var rule = snap.Results.Rules.FirstOrDefault(r => StableId(auditId, r.RuleCode, r.SchemaType) == issueId) ?? throw new NotFoundException("Structured data issue", issueId);
        return (snap.Row, snap.Results, rule);
    }

    private async Task<(StructuredDataRunRow Row, StructuredDataResults Results)?> LoadSnapshotAsync(Guid organizationId, Guid websiteId, Guid auditId, CancellationToken ct)
    {
        var row = await _repo.GetLatestCompletedAsync(organizationId, websiteId, auditId, ct);
        return row is null ? null : (row, ParseResults(row));
    }

    private static StructuredDataResults ParseResults(StructuredDataRunRow e)
    {
        var empty = new StructuredDataResults(Array.Empty<StructuredDataRuleResult>(), 0, 0, 0);
        if (string.IsNullOrWhiteSpace(e.ResultsJson)) return empty;
        try { return JsonSerializer.Deserialize<StructuredDataResults>(e.ResultsJson, Json) ?? empty; }
        catch (JsonException) { return empty; }
    }

    private async Task<CrawlJobRow> EnsureAuditAsync(Guid organizationId, Guid websiteId, Guid auditId, CancellationToken ct)
    {
        _ = await _websites.GetAsync(organizationId, websiteId, ct) ?? throw new NotFoundException("Website", websiteId);
        var job = await _runs.GetDetailAsync(organizationId, auditId, ct);
        if (job is null || job.WebsiteId != websiteId)
        {
            throw new NotFoundException("Audit", auditId);
        }
        return job;
    }

    private static bool IsAll(string? v) => string.IsNullOrWhiteSpace(v) || v.Equals("All", StringComparison.OrdinalIgnoreCase);

    private static int SeverityRank(string severity) => Enum.TryParse<SeoSeverity>(severity, true, out var s) ? (int)s : -1;

    private static string? Trim(string? value, int max) => value is not null && value.Length > max ? value[..max] : value;

    private static ValidationException Invalid(string field, string message) => new(new Dictionary<string, string[]> { [field] = new[] { message } });

    /// <summary>Stable per audit, rule and schema type, so an issue link survives a rerun of the same audit.</summary>
    internal static Guid StableId(Guid auditId, string ruleCode, string schemaType) =>
        new(MD5.HashData(Encoding.UTF8.GetBytes($"structured-data|{auditId:N}|{ruleCode}|{schemaType}")));
}
