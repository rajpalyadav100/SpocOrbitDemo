using System.Globalization;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.AuditHistory;
using SpocOrbit.Platform.Application.Crawling;
using SpocOrbit.Platform.Application.Models.Crawl;
using SpocOrbit.Platform.Application.Models.LinksImages;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Application.Seo.Links;
using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Domain.Exceptions;

namespace SpocOrbit.Platform.Application.Services;

/// <summary>
/// DG-ON-007: Internal Link and Image analysis. Every call first proves the website belongs to the organization and the audit (crawl job) belongs to that
/// website (otherwise 404). A run is queued (one active run per audit) and executed by the worker in three stages: (1) extract links and images from the
/// stored page facts into <c>seo_page_links</c>/<c>seo_page_images</c> (idempotent per occurrence; internal links to already crawled pages reuse the crawl's
/// status, redirect and final URL, so nothing is fetched twice), (2) validate the remaining internal link targets and image URLs once per distinct URL through
/// the safe fetcher with bounded concurrency, per-host pacing and bounded retries, (3) evaluate the rules, upsert findings into <c>seo_findings</c> (deduplicated
/// by fingerprint) and store an immutable per-run snapshot. Reads use that snapshot and the persisted rows, so totals and listings describe one audit.
/// External links are classified and stored but not requested (only internal link targets and images are validated).
/// </summary>
public sealed class LinksImagesService : ILinksImagesService
{
    private const int ExportBatch = 500;
    private const int ExtractBatch = 100;
    private const int ValidationChunk = 25;
    private const int SnapshotEvidenceChars = 400;
    private const int FindingEvidenceChars = 1000;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly ILinksImagesRepository _repo;
    private readonly ICrawlRunRepository _runs;
    private readonly IWebsiteRepository _websites;
    private readonly ICrawlConfigurationRepository _configs;
    private readonly LinkImageRuleEngine _engine;
    private readonly LinkImageValidator _validator;
    private readonly LinksImagesOptions _options;
    private readonly IClock _clock;
    private readonly ILogger<LinksImagesService> _logger;
    private readonly IIssueStatusService _issueStatus;
    private readonly IAuditIssueRunStatusRepository _runStatuses;

    public LinksImagesService(ILinksImagesRepository repo, ICrawlRunRepository runs, IWebsiteRepository websites, ICrawlConfigurationRepository configs,
        LinkImageRuleEngine engine, LinkImageValidator validator, LinksImagesOptions options, IClock clock, ILogger<LinksImagesService> logger,
        IAuditIssueRunStatusRepository runStatuses, IIssueStatusService issueStatus)
    {
        _issueStatus = issueStatus;
        _runStatuses = runStatuses;
        _repo = repo;
        _runs = runs;
        _websites = websites;
        _configs = configs;
        _engine = engine;
        _validator = validator;
        _options = options;
        _clock = clock;
        _logger = logger;
    }

    // ---- run ----

    public async Task<LinksImagesRunResultDto> RunAsync(Guid organizationId, Guid websiteId, Guid auditId, CancellationToken ct = default)
    {
        var job = await EnsureAuditAsync(organizationId, websiteId, auditId, ct);
        if ((CrawlJobStatus)job.Status != CrawlJobStatus.Completed)
        {
            throw new ConflictException("Link and image analysis can only run for a completed audit.");
        }
        if (await _repo.CountPagesWithFactsAsync(organizationId, websiteId, auditId, ct) == 0)
        {
            throw new ConflictException("This audit has no extracted page facts. Run HTML extraction before analyzing links and images.");
        }

        var (id, created) = await _repo.TryEnqueueAsync(organizationId, websiteId, auditId, _clock.UtcNow, LinkImageRuleCatalog.Version, ct);
        if (created)
        {
            _logger.LogInformation("Link and image analysis {RunId} queued for crawl job {CrawlJobId}", id, auditId);
            return new LinksImagesRunResultDto(auditId, id, "Pending", "Link and image analysis queued.", false);
        }

        var active = await _repo.GetActiveAsync(organizationId, websiteId, auditId, ct);
        return new LinksImagesRunResultDto(auditId, id, active?.Status ?? "Pending", "An analysis of this audit is already queued or running.", true);
    }

    public async Task<int> ProcessPendingAsync(TimeSpan lease, CancellationToken ct = default)
    {
        var now = _clock.UtcNow;
        var item = await _repo.ClaimNextAsync(now, now - lease, ct);
        if (item is null) return 0;

        await ExecuteAsync(item, ct);
        return 1;
    }

    private async Task ExecuteAsync(LinksImagesWorkItem item, CancellationToken ct)
    {
        try
        {
            var website = await _websites.GetAsync(item.OrganizationId, item.WebsiteId, ct);
            if (website is null || !Uri.TryCreate(website.Url, UriKind.Absolute, out var site))
            {
                await _repo.FailAsync(item.Id, "WEBSITE_UNAVAILABLE", _clock.UtcNow, ct);
                return;
            }

            var config = await _configs.GetByWebsiteAsync(item.OrganizationId, item.WebsiteId, ct);
            var allowed = ParseDomains(config?.AllowedDomainsJson);

            var pages = await _repo.LoadPagesAsync(item.OrganizationId, item.WebsiteId, item.CrawlJobId, _options.MaxPages + 1, ct);
            if (pages.Count > _options.MaxPages)
            {
                _logger.LogWarning("Link and image analysis {RunId} rejected: crawl job {CrawlJobId} has more than {MaxPages} pages", item.Id, item.CrawlJobId, _options.MaxPages);
                await _repo.FailAsync(item.Id, "TOO_MANY_PAGES", _clock.UtcNow, ct);
                return;
            }

            await ReportAsync(item, "Extracting", ct);
            await ExtractAsync(item, pages, site, allowed, ct);
            await ValidateAsync(item, ct);

            await ReportAsync(item, "Evaluating", ct);
            var links = await _repo.LoadLinksAsync(item.OrganizationId, item.WebsiteId, item.CrawlJobId, _options.MaxLinksPerAudit, ct);
            var images = await _repo.LoadImagesAsync(item.OrganizationId, item.WebsiteId, item.CrawlJobId, _options.MaxImagesPerAudit, ct);
            var audit = new LinkImageAuditContext(pages, links, images, _options, _clock.UtcNow);
            var outcomes = _engine.Evaluate(audit, LinkImageRuleCatalog.Definitions).ToList();

            var persisted = new List<LinkImageRuleOutcome>();
            foreach (var outcome in outcomes)
            {
                persisted.Add(outcome.Failed ? outcome : await PersistAsync(item, outcome, ct));
            }

            var failed = persisted.Where(o => o.Failed).Select(o => o.Rule.RuleCode).ToList();
            var results = BuildResults(audit, persisted.Where(o => !o.Failed).ToList(), failed);
            var issues = results.Rules.Sum(r => r.TotalFindings);
            await _repo.CompleteAsync(item.Id, failed.Count > 0 ? "CompletedWithErrors" : "Completed", issues, JsonSerializer.Serialize(results, Json), _clock.UtcNow, ct);

            _logger.LogInformation(
                "Link and image analysis {RunId} for crawl job {CrawlJobId}: {Links} internal link(s), {Images} image(s), {Issues} issue(s), {Failed} failed rule(s)",
                item.Id, item.CrawlJobId, results.Stats.TotalInternalLinks, results.Stats.ImagesAnalyzed, issues, failed.Count);
        }
        catch (OperationCanceledException)
        {
            throw; // shutdown: the run stays Running and is re-claimed after its lease expires
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Link and image analysis {RunId} failed for crawl job {CrawlJobId}", item.Id, item.CrawlJobId);
            try
            {
                await _repo.FailAsync(item.Id, "ANALYSIS_FAILED", _clock.UtcNow, CancellationToken.None);
            }
            catch (Exception inner)
            {
                _logger.LogError(inner, "Could not mark link and image analysis {RunId} as failed", item.Id);
            }
        }
    }

    private async Task ReportAsync(LinksImagesWorkItem item, string phase, CancellationToken ct)
    {
        var c = await _repo.CountProgressAsync(item.OrganizationId, item.WebsiteId, item.CrawlJobId, ct);
        await _repo.UpdateProgressAsync(item.Id, phase, c.LinksTotal, c.LinksChecked, c.ImagesTotal, c.ImagesChecked, _clock.UtcNow, ct);
    }

    // ---- stage 1: extraction ----

    private async Task ExtractAsync(LinksImagesWorkItem item, IReadOnlyList<LinkPage> pages, Uri site, IReadOnlyList<string> allowed, CancellationToken ct)
    {
        var byUrl = new Dictionary<string, LinkPage>(StringComparer.Ordinal);
        foreach (var p in pages)
        {
            if (UrlNormalizer.Normalize(p.Url) is { } key) byUrl.TryAdd(key, p);
        }

        Guid? after = null;
        int links = 0, images = 0;
        while (true)
        {
            ct.ThrowIfCancellationRequested();
            var batch = await _repo.LoadFactsBatchAsync(item.OrganizationId, item.WebsiteId, item.CrawlJobId, after, ExtractBatch, ct);
            if (batch.Count == 0) break;

            var linkRows = new List<LinksImagesLinkInsert>();
            var imageRows = new List<LinksImagesImageInsert>();
            foreach (var facts in batch)
            {
                foreach (var l in LinkExtraction.ParseLinks(facts.LinksJson, site, _options.AllowSubdomains, allowed))
                {
                    if (links >= _options.MaxLinksPerAudit) break;
                    links++;
                    linkRows.Add(BuildLinkRow(facts.CrawlPageId, l, byUrl));
                }
                foreach (var i in LinkExtraction.ParseImages(facts.ImagesJson))
                {
                    if (images >= _options.MaxImagesPerAudit) break;
                    images++;
                    imageRows.Add(new LinksImagesImageInsert(facts.CrawlPageId, i.ImageUrl, i.NormalizedUrl, i.Alt, i.Decorative, i.Width, i.Height, i.Loading,
                        LinkExtraction.OccurrenceHash("image", facts.CrawlPageId.ToString("N"), i.NormalizedUrl)));
                }
            }

            var now = _clock.UtcNow;
            if (linkRows.Count > 0) await _repo.InsertLinksAsync(item.OrganizationId, item.WebsiteId, item.CrawlJobId, linkRows, now, ct);
            if (imageRows.Count > 0) await _repo.InsertImagesAsync(item.OrganizationId, item.WebsiteId, item.CrawlJobId, imageRows, now, ct);

            after = batch[^1].CrawlPageId;
            if (batch.Count < ExtractBatch) break;
        }
    }

    private LinksImagesLinkInsert BuildLinkRow(Guid pageId, ExtractedLink l, IReadOnlyDictionary<string, LinkPage> byUrl)
    {
        var hash = LinkExtraction.OccurrenceHash("link", pageId.ToString("N"), l.NormalizedTarget, l.Anchor);
        if (!l.Internal)
        {
            return new LinksImagesLinkInsert(pageId, l.TargetUrl, l.NormalizedTarget, null, LinkTypes.External, l.Anchor, l.Rel, l.Nofollow,
                LinkCheckStatuses.Skipped, null, null, null, null, null, hash);
        }

        byUrl.TryGetValue(l.NormalizedTarget, out var target);
        if (target is { StatusCode: { } status } && target.CrawlStatus != (int)CrawlPageStatus.Skipped)
        {
            // The crawl already requested this URL: reuse its status, redirect chain and final URL instead of fetching it again.
            var hops = LinkExtraction.Hops(target.RedirectChainJson, target.Url, target.FinalUrl);
            var final = hops > 0 ? UrlNormalizer.Normalize(target.FinalUrl) ?? target.FinalUrl : null;
            return new LinksImagesLinkInsert(pageId, l.TargetUrl, l.NormalizedTarget, target.CrawlPageId, LinkTypes.Internal, l.Anchor, l.Rel, l.Nofollow,
                LinkCheckStatuses.Checked, status, final, hops, status >= 400, target.FetchedAt ?? _clock.UtcNow, hash);
        }

        return new LinksImagesLinkInsert(pageId, l.TargetUrl, l.NormalizedTarget, target?.CrawlPageId, LinkTypes.Internal, l.Anchor, l.Rel, l.Nofollow,
            LinkCheckStatuses.NotChecked, null, null, null, null, null, hash);
    }

    // ---- stage 2: validation ----

    private async Task ValidateAsync(LinksImagesWorkItem item, CancellationToken ct)
    {
        var targets = await _repo.ListUncheckedLinkTargetsAsync(item.OrganizationId, item.WebsiteId, item.CrawlJobId, _options.MaxValidationsPerRun, ct);
        var remaining = Math.Max(0, _options.MaxValidationsPerRun - targets.Count);
        var imageUrls = remaining == 0
            ? Array.Empty<string>()
            : await _repo.ListUncheckedImageUrlsAsync(item.OrganizationId, item.WebsiteId, item.CrawlJobId, remaining, ct);

        using var gate = new SemaphoreSlim(Math.Max(1, _options.MaxConcurrency));

        // GAP-29: image-header bytes (natural dimensions for IMG-003) are read in the same request and capped per run; once the budget is used up the
        // remaining images are validated from headers only. Concurrent checks may overshoot by at most MaxConcurrency x ImageHeaderMaxBytes.
        var headerBudget = new StrongBox<long>(Math.Max(0, _options.MaxImageHeaderBytesPerRun));

        foreach (var chunk in targets.Chunk(ValidationChunk))
        {
            var results = await Task.WhenAll(chunk.Select(url => BoundedAsync(gate, async () =>
            {
                var r = await _validator.CheckLinkAsync(url, ct);
                return new LinksImagesLinkCheckSave(url, r.CheckStatus, r.HttpStatus, r.FinalUrl, r.Hops, r.IsBroken, r.ErrorCode, _clock.UtcNow);
            }, ct)));
            await _repo.SaveLinkChecksAsync(item.OrganizationId, item.WebsiteId, item.CrawlJobId, results, ct);
            await ReportAsync(item, "ValidatingLinks", ct);
        }

        foreach (var chunk in imageUrls.Chunk(ValidationChunk))
        {
            var results = await Task.WhenAll(chunk.Select(url => BoundedAsync(gate, async () =>
            {
                var headerBytes = Interlocked.Read(ref headerBudget.Value) > 0 ? _options.ImageHeaderMaxBytes : 0;
                var r = await _validator.CheckImageAsync(url, headerBytes, ct);
                if (r.HeaderBytesRead > 0) Interlocked.Add(ref headerBudget.Value, -r.HeaderBytesRead);
                return new LinksImagesImageCheckSave(url, r.Status, r.HttpStatus, r.ContentType, r.Format, r.Bytes, r.ErrorCode, _clock.UtcNow,
                    r.NaturalWidth, r.NaturalHeight);
            }, ct)));
            await _repo.SaveImageChecksAsync(item.OrganizationId, item.WebsiteId, item.CrawlJobId, results, ct);
            await ReportAsync(item, "ValidatingImages", ct);
        }

        // DG-ON-014: external link targets, a bounded number per run, through the same SSRF-guarded and host-rate-limited validator. A failed check is "Failed", never "broken".
        var externalBudget = Math.Max(0, _options.MaxExternalValidationsPerRun);
        if (externalBudget == 0) return;
        var externalTargets = await _repo.ListUncheckedExternalLinkTargetsAsync(item.OrganizationId, item.WebsiteId, item.CrawlJobId, externalBudget, ct);
        foreach (var chunk in externalTargets.Chunk(ValidationChunk))
        {
            var results = await Task.WhenAll(chunk.Select(url => BoundedAsync(gate, async () =>
            {
                var r = await _validator.CheckLinkAsync(url, ct);
                return new LinksImagesLinkCheckSave(url, r.CheckStatus, r.HttpStatus, r.FinalUrl, r.Hops, r.IsBroken, r.ErrorCode, _clock.UtcNow);
            }, ct)));
            await _repo.SaveExternalLinkChecksAsync(item.OrganizationId, item.WebsiteId, item.CrawlJobId, results, ct);
            await ReportAsync(item, "ValidatingLinks", ct);
        }
    }

    private static async Task<T> BoundedAsync<T>(SemaphoreSlim gate, Func<Task<T>> work, CancellationToken ct)
    {
        await gate.WaitAsync(ct);
        try
        {
            return await work();
        }
        finally
        {
            gate.Release();
        }
    }

    // ---- stage 3: evaluation ----

    /// <summary>Writes one rule's findings. A persistence failure marks only that rule Failed, never the whole run.</summary>
    private async Task<LinkImageRuleOutcome> PersistAsync(LinksImagesWorkItem item, LinkImageRuleOutcome outcome, CancellationToken ct)
    {
        var rule = outcome.Rule;
        try
        {
            foreach (var f in outcome.Findings)
            {
                await _repo.UpsertFindingAsync(item.OrganizationId, item.WebsiteId, item.CrawlJobId, rule.RuleCode, rule.RuleVersion, (int)rule.SeoCategory,
                    (int)rule.Severity, f.Url, Truncate(f.Evidence, FindingEvidenceChars), rule.RuleName, LinkImageRuleEngine.Fingerprint(rule.RuleCode, f.Url, f.Key), ct);
            }
            return outcome;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Persisting findings of link/image rule {RuleCode} failed for crawl job {CrawlJobId}", rule.RuleCode, item.CrawlJobId);
            return outcome with { Failed = true };
        }
    }

    private LinksImagesResults BuildResults(LinkImageAuditContext a, IReadOnlyList<LinkImageRuleOutcome> ok, IReadOnlyList<string> failed)
    {
        // Design gap 5: anchor text, alt text and fetch time of each occurrence, looked up once from the audit's own rows.
        var anchors = new Dictionary<(Guid, string), string>();
        foreach (var l in a.Links.Where(l => !string.IsNullOrWhiteSpace(l.Anchor))) anchors.TryAdd((l.SourcePageId, l.TargetUrl), l.Anchor!);
        var alts = new Dictionary<(Guid, string), string?>();
        foreach (var i in a.Images) alts.TryAdd((i.PageId, i.ImageUrl), i.AltText);
        var rules = ok.Select(o => ToRuleResult(o, a, anchors, alts)).ToList();

        var candidates = a.LinkDataAvailable ? a.Evaluable.Where(p => !LinkImageAuditContext.IsHomepage(p)).ToList() : new List<LinkPage>();
        var threshold = a.Options.LowIncomingLinkThreshold;
        var orphans = candidates.Count(p => a.IncomingCount(p.CrawlPageId) == 0);
        var low = candidates.Count(p => a.IncomingCount(p.CrawlPageId) > 0 && a.IncomingCount(p.CrawlPageId) < threshold);
        var linked = a.LinkDataAvailable ? a.Evaluable.Count - orphans - low : 0;

        var stats = new LinksImagesStats(a.InternalLinks.Count, a.Links.Count - a.InternalLinks.Count, a.Evaluable.Count, linked, low, orphans, a.Images.Count,
            a.Images.Count(i => i.AltText is not null), a.InternalLinks.Count(l => l.CheckStatus == LinkCheckStatuses.NotChecked),
            a.InternalLinks.Count(l => l.CheckStatus == LinkCheckStatuses.Failed), a.Images.Count(i => i.Status == ImageCheckStatuses.NotChecked),
            a.PagesDiscovered, a.PagesCrawled, a.PagesExtracted, a.CoveragePercent);
        return new LinksImagesResults(stats, rules, failed);
    }

    private LinksImagesRuleResult ToRuleResult(LinkImageRuleOutcome o, LinkImageAuditContext a, IReadOnlyDictionary<(Guid, string), string> anchors,
        IReadOnlyDictionary<(Guid, string), string?> alts)
    {
        var r = o.Rule;
        var affected = o.Findings.Take(Math.Max(1, _options.MaxAffectedPerRule))
            .Select(f => new LinksImagesAffected(f.CrawlPageId, f.Url, Truncate(f.Evidence, SnapshotEvidenceChars)!, f.TargetUrl, f.HttpStatus, f.FinalUrl, f.Hops, f.ImageUrl,
                f.TargetUrl is null ? null : Truncate(anchors.GetValueOrDefault((f.CrawlPageId, f.TargetUrl)), SnapshotEvidenceChars),
                f.ImageUrl is null ? null : Truncate(alts.GetValueOrDefault((f.CrawlPageId, f.ImageUrl)), SnapshotEvidenceChars),
                a.PageById.TryGetValue(f.CrawlPageId, out var page) ? page.FetchedAt : null))
            .ToList();
        return new LinksImagesRuleResult(r.RuleCode, r.RuleName, r.IssueKind, r.Category, r.Severity.ToString(), r.RuleVersion, r.Description, r.Recommendation,
            o.Findings.Select(f => f.CrawlPageId).Distinct().Count(), o.Findings.Count, affected);
    }

    // ---- reads ----

    public async Task<LinksImagesSummaryDto> GetSummaryAsync(Guid organizationId, Guid websiteId, Guid auditId, CancellationToken ct = default)
    {
        await EnsureAuditAsync(organizationId, websiteId, auditId, ct);
        var snap = await LoadSnapshotAsync(organizationId, websiteId, auditId, ct);
        if (snap is null)
        {
            var active = await _repo.GetActiveAsync(organizationId, websiteId, auditId, ct);
            return new LinksImagesSummaryDto(websiteId, auditId, active?.Status ?? "NotEvaluated", null, null, 0, 0, 0, 0, 0, 0, 0,
                Array.Empty<LinksImagesDistributionItemDto>(), Array.Empty<LinksImagesDistributionItemDto>(), Array.Empty<LinksImagesDistributionItemDto>(),
                Array.Empty<LinksImagesInsightDto>(), new LinksImagesCoverageDto(0, 0, 0, 0), Array.Empty<string>(), new LinksImagesTabCountsDto(0, 0, 0, 0));
        }

        var (row, results) = snap.Value;
        var s = results.Stats;
        int Count(string code) => RuleFindings(results, code);
        var linkRules = results.Rules.Where(r => r.IssueKind == LinkImageRuleCatalog.LinkIssueKind).ToList();
        var imageRules = results.Rules.Where(r => r.IssueKind == LinkImageRuleCatalog.ImageIssueKind).ToList();
        var linkIssues = linkRules.Sum(r => r.TotalFindings);
        var imageIssues = imageRules.Sum(r => r.TotalFindings);

        // GAP-11: change figures are computed here (was in the browser), against the most recent earlier analyzed audit, as Content Quality does (DG-ON-006).
        var previous = (await _repo.ListLatestPerAuditAsync(organizationId, websiteId, 6, ct))
            .FirstOrDefault(e => e.CrawlJobId != auditId && e.CompletedAt is not null && row.CompletedAt is not null && e.CompletedAt < row.CompletedAt);
        var changes = Changes(results, previous is null ? null : ParseResults(previous));

        var internalDistribution = new[]
        {
            new LinksImagesDistributionItemDto("linked", "Linked Pages", s.LinkedPages),
            new LinksImagesDistributionItemDto("low", "Low Linked Pages", s.LowLinkedPages),
            new LinksImagesDistributionItemDto("orphan", "Orphan (Candidate)", s.OrphanCandidates)
        };

        var insights = new List<LinksImagesInsightDto>();
        if (s.PagesEvaluated > 0)
        {
            var withLinks = Pct(s.LinkedPages + s.LowLinkedPages, s.PagesEvaluated);
            insights.Add(new LinksImagesInsightDto(withLinks >= 90 ? "success" : "warning", $"{withLinks:0.#}% of pages have incoming internal links"));
        }
        insights.Add(Count("LINK-001") > 0
            ? new LinksImagesInsightDto("warning", $"{Count("LINK-001")} broken internal link(s) found")
            : new LinksImagesInsightDto("success", "No broken internal links were confirmed"));
        if (s.OrphanCandidates > 0)
            insights.Add(new LinksImagesInsightDto("warning", $"{s.OrphanCandidates} orphan page candidate(s), based on crawl coverage of {s.CoveragePercent:0.#}%"));
        if (s.ImagesAnalyzed > 0)
        {
            var withAlt = Pct(s.ImagesWithAlt, s.ImagesAnalyzed);
            insights.Add(new LinksImagesInsightDto(withAlt >= 95 ? "success" : "warning", $"{withAlt:0.#}% of images have alt attributes"));
        }
        if (Count("IMG-002") > 0) insights.Add(new LinksImagesInsightDto("info", $"{Count("IMG-002")} image(s) have large payloads"));
        if (s.LinksNotValidated + s.LinksValidationFailed > 0)
            insights.Add(new LinksImagesInsightDto("info", $"{s.LinksNotValidated + s.LinksValidationFailed} internal link(s) could not be validated and are not reported as broken"));

        return new LinksImagesSummaryDto(websiteId, auditId, row.Status, row.CompletedAt, row.RuleSetVersion, s.TotalInternalLinks, s.OutgoingLinks, Count("LINK-001"),
            Count("LINK-002"), s.OrphanCandidates, s.ImagesAnalyzed, imageIssues,
            linkRules.Select(r => new LinksImagesDistributionItemDto(r.RuleCode, r.RuleName, r.TotalFindings)).ToList(),
            imageRules.Select(r => new LinksImagesDistributionItemDto(r.RuleCode, r.RuleName, r.TotalFindings)).ToList(),
            internalDistribution, insights, new LinksImagesCoverageDto(s.PagesDiscovered, s.PagesCrawled, s.PagesExtracted, s.CoveragePercent), results.FailedRules,
            new LinksImagesTabCountsDto(linkIssues, imageIssues, s.TotalInternalLinks, s.ImagesAnalyzed), changes);
    }

    public async Task<PagedResult<LinksImagesIssueDto>> ListIssuesAsync(Guid organizationId, Guid websiteId, Guid auditId, LinksImagesIssueFilter filter, int page,
        int pageSize, CancellationToken ct = default)
    {
        await EnsureAuditAsync(organizationId, websiteId, auditId, ct);
        var req = new PageRequest { Page = page, PageSize = pageSize };
        var snap = await LoadSnapshotAsync(organizationId, websiteId, auditId, ct);
        if (snap is null) return new PagedResult<LinksImagesIssueDto>(Array.Empty<LinksImagesIssueDto>(), req.Page, req.PageSize, 0);

        var all = FilterAndSortIssues(await BuildIssuesAsync(organizationId, websiteId, auditId, snap.Value, ct), filter);
        return new PagedResult<LinksImagesIssueDto>(all.Skip(req.Offset).Take(req.PageSize).ToList(), req.Page, req.PageSize, all.Count);
    }

    public async Task<PagedResult<LinksImagesLinkDto>> ListInternalLinksAsync(Guid organizationId, Guid websiteId, Guid auditId, LinksImagesLinkFilter filter,
        int page, int pageSize, CancellationToken ct = default)
    {
        await EnsureAuditAsync(organizationId, websiteId, auditId, ct);
        var req = new PageRequest { Page = page, PageSize = pageSize };
        var result = await _repo.ListLinksAsync(organizationId, websiteId, auditId, filter, req.Offset, req.PageSize, ct);
        return new PagedResult<LinksImagesLinkDto>(result.Items.Select(ToLinkDto).ToList(), req.Page, req.PageSize, result.TotalCount);
    }

    public async Task<PagedResult<LinksImagesImageDto>> ListImagesAsync(Guid organizationId, Guid websiteId, Guid auditId, LinksImagesImageFilter filter, int page,
        int pageSize, CancellationToken ct = default)
    {
        await EnsureAuditAsync(organizationId, websiteId, auditId, ct);
        var req = new PageRequest { Page = page, PageSize = pageSize };
        var result = await _repo.ListImagesAsync(organizationId, websiteId, auditId, filter, _options.LargeImageBytes, req.Offset, req.PageSize, ct);
        return new PagedResult<LinksImagesImageDto>(result.Items.Select(ToImageDto).ToList(), req.Page, req.PageSize, result.TotalCount);
    }

    public async Task<LinksImagesIssueDetailDto> GetIssueAsync(Guid organizationId, Guid websiteId, Guid auditId, Guid issueId, CancellationToken ct = default)
    {
        await EnsureAuditAsync(organizationId, websiteId, auditId, ct);
        var (row, results, rule) = await FindIssueAsync(organizationId, websiteId, auditId, issueId, ct);

        var dates = (await _repo.ListFindingDatesAsync(organizationId, websiteId, ct)).FirstOrDefault(d => d.RuleCode == rule.RuleCode);
        var statuses = await StatusMapAsync(organizationId, websiteId, ct);
        var issue = ToIssue(rule, auditId, row, dates, statuses, await RunStatusMapAsync(organizationId, websiteId, auditId, ct));

        var affected = rule.Affected.Take(Math.Max(1, _options.DetailAffectedLimit)).Select(ToAffectedDto).ToList();
        var s = results.Stats;
        return new LinksImagesIssueDetailDto(issue, auditId, rule.RuleVersion, rule.Description, rule.Recommendation,
            rule.TotalFindings == 0 ? "No action needed." : $"Review {rule.AffectedPages} affected page(s): {rule.Recommendation}", rule.TotalFindings, affected,
            affected.FirstOrDefault(), row.CompletedAt, new LinksImagesCoverageDto(s.PagesDiscovered, s.PagesCrawled, s.PagesExtracted, s.CoveragePercent),
            await BuildHistoryAsync(organizationId, websiteId, rule.RuleCode, ct));
    }

    // ---- status ----

    public async Task<LinksImagesStatusUpdateDto> UpdateIssueStatusAsync(Guid organizationId, Guid userId, Guid websiteId, Guid auditId, Guid issueId, string status,
        CancellationToken ct = default)
    {
        await EnsureAuditAsync(organizationId, websiteId, auditId, ct);

        // GAP-18: Open/InReview/Accepted/Ignored/Fixed are the unified issue status, applied to the rule's findings across the website (rule-wide scope kept
        // on purpose). GAP-10: IgnoredThisRun stays a per-audit overlay outside the unified status. Resolved only follows a passed verification.
        var overlay = string.Equals(status, LinksImagesIssueStatuses.IgnoredThisRun, StringComparison.OrdinalIgnoreCase);
        var name = overlay ? LinksImagesIssueStatuses.IgnoredThisRun
            : IssueStatuses.Normalize(status) ?? throw Invalid("status", "Status must be Open, InReview, Accepted, Ignored, Fixed or IgnoredThisRun. Resolved is set only after a passed verification.");

        var (_, _, rule) = await FindIssueAsync(organizationId, websiteId, auditId, issueId, ct);
        int changed;
        if (overlay)
        {
            if (rule.TotalFindings == 0) throw new ConflictException("This issue has no findings in this audit.");
            var website = (await StatusMapAsync(organizationId, websiteId, ct)).GetValueOrDefault(rule.RuleCode);
            if (website is { IgnoredCount: > 0, OpenCount: 0 }) throw new ConflictException("This rule is ignored for the website. Reopen it first.");
            await _runStatuses.UpsertAsync(organizationId, websiteId, auditId, AuditIssueModules.LinksImages, rule.RuleCode, name, ct);
            changed = 0; // no finding changes: the overlay belongs to this audit
        }
        else
        {
            var change = await _issueStatus.SetIssueStatusAsync(organizationId, userId, websiteId, IssueStatusTarget.ForRule(rule.RuleCode), name, ct);
            // A website-wide status supersedes this audit's overlay (including a pre-GAP-18 per-audit Fixed), so the tab shows what was just set.
            await _runStatuses.DeleteAsync(organizationId, websiteId, auditId, AuditIssueModules.LinksImages, rule.RuleCode, ct);
            changed = change.Findings;
        }

        // Structured, PII-free audit trail of the change (the actor is the authenticated caller of this organization's request).
        _logger.LogInformation("Link/image issue {RuleCode} set to {Status} for website {WebsiteId} ({Findings} finding(s)) in organization {OrganizationId}",
            rule.RuleCode, name, websiteId, changed, organizationId);
        return new LinksImagesStatusUpdateDto(issueId, rule.RuleCode, name, changed);
    }

    // ---- export ----

    public async Task<LinksImagesExportDto> PrepareExportAsync(Guid organizationId, Guid websiteId, Guid auditId, string scope, LinksImagesIssueFilter issueFilter,
        LinksImagesLinkFilter linkFilter, LinksImagesImageFilter imageFilter, CancellationToken ct = default)
    {
        await EnsureAuditAsync(organizationId, websiteId, auditId, ct);
        var stamp = _clock.UtcNow.ToString("yyyyMMdd", CultureInfo.InvariantCulture);

        if (string.Equals(scope, LinksImagesExportScopes.Issues, StringComparison.OrdinalIgnoreCase))
        {
            var snap = await LoadSnapshotAsync(organizationId, websiteId, auditId, ct)
                       ?? throw new ConflictException("Run a link and image analysis for this audit before exporting.");
            var issues = FilterAndSortIssues(await BuildIssuesAsync(organizationId, websiteId, auditId, snap, ct), issueFilter);
            return new LinksImagesExportDto($"links-images-issues-{stamp}.csv", async (stream, token) =>
            {
                await using var w = new StreamWriter(stream, new UTF8Encoding(false), 4096, leaveOpen: true);
                await w.WriteLineAsync("Rule Code,Rule Name,Type,Category,Severity,Rule Version,Affected Pages,Occurrences,Status,First Detected,Last Detected,Recommendation");
                foreach (var i in issues)
                {
                    token.ThrowIfCancellationRequested();
                    await w.WriteLineAsync(string.Join(',', Cell(i.RuleCode), Cell(i.RuleName), Cell(i.Type), Cell(i.Category), Cell(i.Severity), Cell(i.RuleVersion),
                        Num(i.AffectedPages), Num(i.Occurrences), Cell(i.Status), Cell(i.FirstDetectedAt?.ToString("O")), Cell(i.LastDetectedAt?.ToString("O")),
                        Cell(i.Recommendation)));
                }
                await w.FlushAsync(token);
            });
        }

        if (string.Equals(scope, LinksImagesExportScopes.Links, StringComparison.OrdinalIgnoreCase))
        {
            return new LinksImagesExportDto($"links-{stamp}.csv", async (stream, token) =>
            {
                await using var w = new StreamWriter(stream, new UTF8Encoding(false), 4096, leaveOpen: true);
                await w.WriteLineAsync("Source URL,Target URL,Anchor Text,Link Type,HTTP Status,Final URL,Redirect Hops,Validation Status,Nofollow,Incoming Links,Outgoing Links");
                Guid? afterId = null;
                while (true)
                {
                    token.ThrowIfCancellationRequested();
                    var batch = await _repo.ExportLinksBatchAsync(organizationId, websiteId, auditId, linkFilter, afterId, ExportBatch, token);
                    foreach (var r in batch)
                    {
                        var d = ToLinkDto(r);
                        await w.WriteLineAsync(string.Join(',', Cell(d.SourceUrl), Cell(d.TargetUrl), Cell(d.AnchorText), Cell(d.LinkType), Num(d.HttpStatusCode),
                            Cell(d.FinalUrl), Num(d.RedirectHopCount), Cell(d.ValidationStatus), d.IsNofollow ? "true" : "false", Num(d.IncomingLinkCount),
                            Num(d.OutgoingLinkCount)));
                    }
                    await w.FlushAsync(token);
                    if (batch.Count < ExportBatch) break;
                    afterId = batch[^1].Id;
                }
            });
        }

        if (!string.Equals(scope, LinksImagesExportScopes.Images, StringComparison.OrdinalIgnoreCase))
        {
            throw Invalid("scope", "Scope must be issues, links or images.");
        }

        return new LinksImagesExportDto($"images-{stamp}.csv", async (stream, token) =>
        {
            await using var w = new StreamWriter(stream, new UTF8Encoding(false), 4096, leaveOpen: true);
            await w.WriteLineAsync("Page URL,Image URL,Alt Status,Alt Text,Width,Height,Natural Width,Natural Height,Size (bytes),Content Type,Format,Validation Status,HTTP Status");
            Guid? afterId = null;
            while (true)
            {
                token.ThrowIfCancellationRequested();
                var batch = await _repo.ExportImagesBatchAsync(organizationId, websiteId, auditId, imageFilter, _options.LargeImageBytes, afterId, ExportBatch, token);
                foreach (var r in batch)
                {
                    var d = ToImageDto(r);
                    await w.WriteLineAsync(string.Join(',', Cell(d.PageUrl), Cell(d.ImageUrl), Cell(d.AltStatus), Cell(d.AltText), Num(d.WidthAttribute),
                        Num(d.HeightAttribute), Num(d.NaturalWidth), Num(d.NaturalHeight), Num(d.FileSizeBytes), Cell(d.ContentType), Cell(d.Format),
                        Cell(d.ValidationStatus), Num(d.HttpStatusCode)));
                }
                await w.FlushAsync(token);
                if (batch.Count < ExportBatch) break;
                afterId = batch[^1].Id;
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

    private static string Num(long? value) => value?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;

    // ---- mapping ----

    private static LinksImagesLinkDto ToLinkDto(LinksImagesLinkRow r) =>
        new(r.Id, r.SourcePageId, r.SourceUrl, r.TargetUrl, r.NormalizedTargetUrl, r.TargetPageId, r.LinkType == LinkTypes.Internal ? "Internal" : "External",
            r.AnchorText, r.Rel, r.IsNofollow, r.HttpStatusCode, r.FinalUrl, r.RedirectHopCount, r.RedirectHopCount is > 0, r.IsBroken, LinkStatusName(r.CheckStatus),
            r.CheckedAt, r.IncomingLinkCount, r.OutgoingLinkCount);

    private static LinksImagesImageDto ToImageDto(LinksImagesImageRow r) =>
        new(r.Id, r.PageId, r.PageUrl, r.ImageUrl, r.AltText, r.AltText is null ? "Missing" : r.AltText.Length == 0 ? "Empty" : "Present", r.IsDecorativeCandidate,
            r.WidthAttribute, r.HeightAttribute, r.NaturalWidth, r.NaturalHeight, r.FileSizeBytes, r.ContentType, r.Format, r.Loading, ImageStatusName(r.Status),
            r.HttpStatusCode, r.CheckedAt);

    private static string LinkStatusName(int status) => status switch
    {
        LinkCheckStatuses.Checked => "Checked",
        LinkCheckStatuses.Skipped => "Skipped",
        LinkCheckStatuses.Failed => "Failed",
        _ => "NotChecked"
    };

    private static string ImageStatusName(int status) => status switch
    {
        ImageCheckStatuses.Available => "Available",
        ImageCheckStatuses.Broken => "Broken",
        ImageCheckStatuses.Skipped => "Skipped",
        ImageCheckStatuses.Failed => "Failed",
        _ => "NotChecked"
    };

    private static LinksImagesAffectedPageDto ToAffectedDto(LinksImagesAffected a) =>
        new(a.CrawlPageId, a.Url, a.Evidence, a.TargetUrl, a.HttpStatus, a.FinalUrl, a.Hops, a.ImageUrl, a.AnchorText, a.AltText, a.LastCrawledAt);

    // ---- helpers ----

    private static IOrderedEnumerable<T> Order<T, TKey>(IEnumerable<T> source, Func<T, TKey> key, bool desc, IComparer<TKey>? comparer = null) =>
        desc ? source.OrderByDescending(key, comparer) : source.OrderBy(key, comparer);

    private async Task<IReadOnlyDictionary<string, LinksImagesRuleStatusRow>> StatusMapAsync(Guid organizationId, Guid websiteId, CancellationToken ct) =>
        (await _repo.ListRuleStatusesAsync(organizationId, websiteId, ct)).GroupBy(s => s.RuleCode).ToDictionary(g => g.Key, g => g.First());

    /// <summary>GAP-10: per-audit statuses (IgnoredThisRun/Fixed) of this audit's rules, keyed by rule code.</summary>
    private async Task<IReadOnlyDictionary<string, string>> RunStatusMapAsync(Guid organizationId, Guid websiteId, Guid auditId, CancellationToken ct) =>
        (await _runStatuses.ListForAuditsAsync(organizationId, websiteId, AuditIssueModules.LinksImages, new[] { auditId }, ct))
        .GroupBy(s => s.RuleCode).ToDictionary(g => g.Key, g => g.First().Status);

    /// <summary>Resolved when nothing is affected; Ignored when every persisted finding of the rule is ignored (website-wide); then the per-audit overlay
    /// (GAP-10: IgnoredThisRun, or a pre-GAP-18 Fixed); then (GAP-18) the shared lifecycle status (InReview, Accepted, Fixed); otherwise Open.</summary>
    private static string IssueStatus(LinksImagesRuleResult r, IReadOnlyDictionary<string, LinksImagesRuleStatusRow> statuses, IReadOnlyDictionary<string, string> runStatuses)
    {
        if (r.TotalFindings == 0) return LinksImagesIssueStatuses.Resolved;
        var s = statuses.GetValueOrDefault(r.RuleCode);
        return IssueStatuses.ForRule(s is { IgnoredCount: > 0, OpenCount: 0 }, s?.ReviewStatus, runStatuses.GetValueOrDefault(r.RuleCode));
    }

    private async Task<IReadOnlyList<LinksImagesIssueDto>> BuildIssuesAsync(Guid organizationId, Guid websiteId, Guid auditId,
        (LinksImagesRunRow Row, LinksImagesResults Results) snap, CancellationToken ct)
    {
        var dates = (await _repo.ListFindingDatesAsync(organizationId, websiteId, ct)).GroupBy(d => d.RuleCode).ToDictionary(g => g.Key, g => g.First());
        var statuses = await StatusMapAsync(organizationId, websiteId, ct);
        var runStatuses = await RunStatusMapAsync(organizationId, websiteId, auditId, ct);
        return snap.Results.Rules.Select(r => ToIssue(r, auditId, snap.Row, dates.GetValueOrDefault(r.RuleCode), statuses, runStatuses)).ToList();
    }

    private static LinksImagesIssueDto ToIssue(LinksImagesRuleResult r, Guid auditId, LinksImagesRunRow row, LinksImagesFindingDateRow? dates,
        IReadOnlyDictionary<string, LinksImagesRuleStatusRow> statuses, IReadOnlyDictionary<string, string> runStatuses)
    {
        var first = r.Affected.FirstOrDefault();
        var sample = first is null ? null : $"{r.AffectedPages} page(s), e.g. {first.Url}: {first.Evidence}";
        var firstDetected = dates is null ? row.CompletedAt : (row.CompletedAt is { } c && c < dates.FirstSeenAt ? c : dates.FirstSeenAt);
        return new LinksImagesIssueDto(StableId(auditId, r.RuleCode), r.RuleCode, r.RuleName, r.IssueKind, r.Category, r.Severity, r.RuleVersion, r.AffectedPages,
            r.TotalFindings, IssueStatus(r, statuses, runStatuses), sample, r.Recommendation, firstDetected, row.CompletedAt);
    }

    private static IReadOnlyList<LinksImagesIssueDto> FilterAndSortIssues(IReadOnlyList<LinksImagesIssueDto> issues, LinksImagesIssueFilter f)
    {
        var q = issues.AsEnumerable();
        if (!string.IsNullOrWhiteSpace(f.Search))
        {
            var s = f.Search.Trim();
            q = q.Where(i => i.RuleCode.Contains(s, StringComparison.OrdinalIgnoreCase) || i.RuleName.Contains(s, StringComparison.OrdinalIgnoreCase)
                             || (i.SampleEvidence?.Contains(s, StringComparison.OrdinalIgnoreCase) ?? false));
        }
        if (!IsAll(f.Type)) q = q.Where(i => string.Equals(i.Type, f.Type, StringComparison.OrdinalIgnoreCase));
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
            _ => q.OrderByDescending(i => SeverityRank(i.Severity)).ThenByDescending(i => i.Occurrences)
        };
        return ordered.ThenBy(i => i.RuleCode, StringComparer.Ordinal).ToList();
    }

    private async Task<(LinksImagesRunRow Row, LinksImagesResults Results, LinksImagesRuleResult Rule)> FindIssueAsync(Guid organizationId, Guid websiteId,
        Guid auditId, Guid issueId, CancellationToken ct)
    {
        var snap = await LoadSnapshotAsync(organizationId, websiteId, auditId, ct) ?? throw new NotFoundException("Link/image issue", issueId);
        var rule = snap.Results.Rules.FirstOrDefault(r => StableId(auditId, r.RuleCode) == issueId) ?? throw new NotFoundException("Link/image issue", issueId);
        return (snap.Row, snap.Results, rule);
    }

    private async Task<IReadOnlyList<LinksImagesIssueHistoryDto>> BuildHistoryAsync(Guid organizationId, Guid websiteId, string ruleCode, CancellationToken ct)
    {
        var history = new List<LinksImagesIssueHistoryDto>();
        var audits = await _repo.ListLatestPerAuditAsync(organizationId, websiteId, 6, ct);
        // GAP-10: each audit shows its own per-run status (a Fixed or IgnoredThisRun of one audit does not carry into the next).
        var runStatuses = (await _runStatuses.ListForAuditsAsync(organizationId, websiteId, AuditIssueModules.LinksImages,
                audits.Select(a => a.CrawlJobId).Distinct().ToList(), ct))
            .Where(s => s.RuleCode == ruleCode).GroupBy(s => s.AuditId).ToDictionary(g => g.Key, g => g.First().Status);
        foreach (var e in audits)
        {
            var r = ParseResults(e).Rules.FirstOrDefault(x => x.RuleCode == ruleCode);
            if (r is null || e.CompletedAt is null) continue;
            history.Add(new LinksImagesIssueHistoryDto(e.CrawlJobId, e.CompletedAt.Value, r.AffectedPages,
                r.TotalFindings == 0 ? LinksImagesIssueStatuses.Resolved : runStatuses.GetValueOrDefault(e.CrawlJobId) ?? LinksImagesIssueStatuses.Open));
        }
        return history.OrderByDescending(h => h.EvaluatedAt).ToList();
    }

    private async Task<(LinksImagesRunRow Row, LinksImagesResults Results)?> LoadSnapshotAsync(Guid organizationId, Guid websiteId, Guid auditId, CancellationToken ct)
    {
        var row = await _repo.GetLatestCompletedAsync(organizationId, websiteId, auditId, ct);
        return row is null ? null : (row, ParseResults(row));
    }

    private static int RuleFindings(LinksImagesResults results, string ruleCode) =>
        results.Rules.FirstOrDefault(r => r.RuleCode == ruleCode)?.TotalFindings ?? 0;

    /// <summary>GAP-11: the seven KPI card figures of a snapshot, keyed by their camelCase summary field name, computed exactly as the summary computes them.</summary>
    private static IReadOnlyList<(string Key, int Value)> KpiFigures(LinksImagesResults results) => new[]
    {
        ("totalInternalLinks", results.Stats.TotalInternalLinks),
        ("outgoingLinks", results.Stats.OutgoingLinks),
        ("brokenInternalLinks", RuleFindings(results, "LINK-001")),
        ("redirectingInternalLinks", RuleFindings(results, "LINK-002")),
        ("orphanPageCandidates", results.Stats.OrphanCandidates),
        ("imagesAnalyzed", results.Stats.ImagesAnalyzed),
        ("imageIssues", results.Rules.Where(r => r.IssueKind == LinkImageRuleCatalog.ImageIssueKind).Sum(r => r.TotalFindings))
    };

    /// <summary>GAP-11: percentage change of each KPI versus the previous analyzed audit (1 decimal); a KPI with a zero previous value is omitted, and null
    /// is returned when there is no previous audit or nothing to compare.</summary>
    private static IReadOnlyDictionary<string, double>? Changes(LinksImagesResults current, LinksImagesResults? previous)
    {
        if (previous is null) return null;
        var before = KpiFigures(previous).ToDictionary(k => k.Key, k => k.Value);
        var map = new Dictionary<string, double>();
        foreach (var (key, now) in KpiFigures(current))
        {
            var prev = before[key];
            if (prev != 0) map[key] = Math.Round(100.0 * (now - prev) / prev, 1);
        }
        return map.Count == 0 ? null : map;
    }

    private static LinksImagesResults ParseResults(LinksImagesRunRow e)
    {
        var empty = new LinksImagesResults(new LinksImagesStats(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0), Array.Empty<LinksImagesRuleResult>(), Array.Empty<string>());
        if (string.IsNullOrWhiteSpace(e.ResultsJson)) return empty;
        try
        {
            return JsonSerializer.Deserialize<LinksImagesResults>(e.ResultsJson, Json) ?? empty;
        }
        catch (JsonException)
        {
            return empty;
        }
    }

    private static IReadOnlyList<string> ParseDomains(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return Array.Empty<string>();
        try
        {
            return JsonSerializer.Deserialize<string[]>(json) ?? Array.Empty<string>();
        }
        catch (JsonException)
        {
            return Array.Empty<string>();
        }
    }

    private static string? Truncate(string? value, int max) => value is not null && value.Length > max ? value[..max] : value;

    private static double Pct(int part, int total) => total == 0 ? 0 : Math.Round(100.0 * part / total, 1);

    private static bool IsAll(string? v) => string.IsNullOrWhiteSpace(v) || v.Equals("All", StringComparison.OrdinalIgnoreCase);

    private static int SeverityRank(string severity) => Enum.TryParse<SeoSeverity>(severity, true, out var s) ? (int)s : -1;

    /// <summary>Stable per audit and rule, so an issue link survives a rerun of the same audit.</summary>
    internal static Guid StableId(Guid auditId, string ruleCode) =>
        new(MD5.HashData(Encoding.UTF8.GetBytes($"links-images|{auditId:N}|{ruleCode}")));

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

    private static ValidationException Invalid(string field, string message) =>
        new(new Dictionary<string, string[]> { [field] = new[] { message } });
}
