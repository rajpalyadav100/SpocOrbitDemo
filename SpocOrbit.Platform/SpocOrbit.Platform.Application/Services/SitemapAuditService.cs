using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Crawling;
using SpocOrbit.Platform.Application.Models.AuditHistory;
using SpocOrbit.Platform.Application.Models.Crawl;
using SpocOrbit.Platform.Application.Models.Sitemap;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Application.Seo.Sitemap;
using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Domain.Exceptions;

namespace SpocOrbit.Platform.Application.Services;

/// <summary>
/// BE-ON-008: sitemap discovery, parsing and indexability validation. Every call first proves the website belongs to the organization and the audit (crawl job)
/// belongs to that website (otherwise 404). A run is queued (one active run per audit) and executed by the existing background-worker pattern in stages:
/// (1) discovery from robots.txt and the common locations, then breadth-first download of sitemaps and nested indexes through the SSRF-guarded text fetcher
/// (bounded concurrency, request pacing, bounded retries, size/URL/depth/file caps, visited set against loops - one failing file never stops the others),
/// (2) pure evaluation of SM-001..SM-011 and comparison with the audit's crawl pages and page facts, (3) idempotent persistence of files, URLs and findings
/// (<c>seo_findings</c>, deduplicated by fingerprint) and an immutable snapshot. Reads use the persisted rows and that snapshot, so totals and listings describe
/// one audit. Untrusted XML is never logged or stored; only short evidence strings are.
/// </summary>
public sealed class SitemapAuditService : ISitemapAuditService
{
    private const int EvidenceChars = 1000;
    private const int SnapshotEvidenceChars = 400;
    private const int ReferenceChars = 300;
    private const int UrlColumnChars = 2000;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly ISitemapAuditRepository _repo;
    private readonly ICrawlRunRepository _runs;
    private readonly IWebsiteRepository _websites;
    private readonly ICrawlConfigurationRepository _configs;
    private readonly ITextResourceFetcher _fetcher;
    private readonly SitemapAuditOptions _options;
    private readonly CrawlerOptions _crawler;
    private readonly IClock _clock;
    private readonly ILogger<SitemapAuditService> _logger;
    private readonly IAuditIssueRunStatusRepository _runStatuses;
    private readonly IIssueStatusService _issueStatus;

    public SitemapAuditService(ISitemapAuditRepository repo, ICrawlRunRepository runs, IWebsiteRepository websites, ICrawlConfigurationRepository configs,
        ITextResourceFetcher fetcher, SitemapAuditOptions options, CrawlerOptions crawler, IClock clock, ILogger<SitemapAuditService> logger,
        IAuditIssueRunStatusRepository runStatuses, IIssueStatusService issueStatus)
    {
        _runStatuses = runStatuses;
        _issueStatus = issueStatus;
        _repo = repo;
        _runs = runs;
        _websites = websites;
        _configs = configs;
        _fetcher = fetcher;
        _options = options;
        _crawler = crawler;
        _clock = clock;
        _logger = logger;
    }

    // ---- run ----

    public async Task<SitemapRunResultDto> RunAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default)
    {
        var job = await EnsureAuditAsync(organizationId, websiteId, crawlJobId, ct);
        if ((CrawlJobStatus)job.Status != CrawlJobStatus.Completed)
        {
            throw new ConflictException("Sitemap validation can only run for a completed audit.");
        }

        var (id, created) = await _repo.TryEnqueueAsync(organizationId, websiteId, crawlJobId, _clock.UtcNow, SitemapRuleCatalog.Version, ct);
        if (created)
        {
            _logger.LogInformation("Sitemap validation {RunId} queued for crawl job {CrawlJobId}", id, crawlJobId);
            return new SitemapRunResultDto(crawlJobId, id, "Pending", "Sitemap validation queued.", false);
        }

        var active = await _repo.GetActiveAsync(organizationId, websiteId, crawlJobId, ct);
        return new SitemapRunResultDto(crawlJobId, id, active?.Status ?? "Pending", "A sitemap validation of this audit is already queued or running.", true);
    }

    public async Task<int> ProcessPendingAsync(TimeSpan lease, CancellationToken ct = default)
    {
        var now = _clock.UtcNow;
        var item = await _repo.ClaimNextAsync(now, now - lease, ct);
        if (item is null) return 0;

        await ExecuteAsync(item, ct);
        return 1;
    }

    private async Task ExecuteAsync(SitemapWorkItem item, CancellationToken ct)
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
            bool InScope(Uri u) => UrlNormalizer.IsSameSite(site, u, _options.AllowSubdomains) || allowed.Any(d => HostMatches(u.Host, d));

            await _repo.UpdateProgressAsync(item.Id, "Discovering", 0, _clock.UtcNow, ct);
            var pacer = new Pacer(_options.MinRequestIntervalMilliseconds);
            var robotsUrl = new Uri(site, "/robots.txt").ToString();
            var robotsFetch = await FetchWithRetryAsync(robotsUrl, _crawler.MaxRobotsBytes, pacer, ct);
            var robotsAvailable = robotsFetch.StatusCode is >= 200 and < 300 && robotsFetch.Text is not null;
            var robots = robotsAvailable ? RobotsPolicy.Parse(robotsFetch.Text, _crawler.UserAgent) : RobotsPolicy.AllowAll;

            var robotsProblems = new List<SitemapChildProblem>();
            var files = await DiscoverAsync(item, site, robots, robotsAvailable, InScope, pacer, robotsProblems, ct);

            await _repo.UpdateProgressAsync(item.Id, "Comparing", files.Count, _clock.UtcNow, ct);
            var pages = await _repo.LoadCrawlPagesAsync(item.OrganizationId, item.WebsiteId, item.CrawlJobId, _options.MaxCrawlPages, ct);
            var definitions = SitemapRuleCatalog.Resolve(_options.SeverityOverrides);
            var evaluation = SitemapRuleEvaluator.Evaluate(
                new SitemapAuditContext(site, robotsUrl, files, pages, robots, robotsAvailable, robotsProblems, InScope), definitions);

            await _repo.UpdateProgressAsync(item.Id, "Persisting", files.Count, _clock.UtcNow, ct);
            var persistFailures = await PersistFilesAsync(item, files, ct);
            var failedRules = await PersistFindingsAsync(item, evaluation, definitions, ct);

            var results = BuildResults(evaluation, definitions, failedRules);
            var issues = results.Rules.Sum(r => r.AffectedUrls);
            var status = failedRules.Count > 0 || persistFailures > 0 ? SitemapProcessingStatuses.CompletedWithErrors : SitemapProcessingStatuses.Completed;
            await _repo.CompleteAsync(item.Id, status, files.Count, issues, JsonSerializer.Serialize(results, Json), _clock.UtcNow, ct);

            _logger.LogInformation(
                "Sitemap validation {RunId} for crawl job {CrawlJobId}: {Files} sitemap file(s), {Urls} URL(s), {Issues} issue(s), {FailedRules} failed rule(s), {PersistFailures} persistence failure(s)",
                item.Id, item.CrawlJobId, files.Count, evaluation.Comparison.TotalSitemapUrls, issues, failedRules.Count, persistFailures);
        }
        catch (OperationCanceledException)
        {
            throw; // shutdown: the run stays Running and is re-claimed after its lease expires
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Sitemap validation {RunId} failed for crawl job {CrawlJobId}", item.Id, item.CrawlJobId);
            try
            {
                await _repo.FailAsync(item.Id, "SITEMAP_VALIDATION_FAILED", _clock.UtcNow, CancellationToken.None);
            }
            catch (Exception inner)
            {
                _logger.LogError(inner, "Could not mark sitemap validation {RunId} as failed", item.Id);
            }
        }
    }

    // ---- stage 1: discovery and download ----

    private sealed record Pending(string Url, string? ParentUrl, string Source, int Depth);

    private async Task<List<SitemapFileRecord>> DiscoverAsync(SitemapWorkItem item, Uri site, RobotsPolicy robots, bool robotsAvailable, Func<Uri, bool> inScope,
        Pacer pacer, List<SitemapChildProblem> robotsProblems, CancellationToken ct)
    {
        var files = new List<SitemapFileRecord>();
        var byUrl = new Dictionary<string, SitemapFileRecord>(StringComparer.Ordinal);
        var visited = new HashSet<string>(StringComparer.Ordinal);
        var level = new List<Pending>();

        if (robotsAvailable)
        {
            foreach (var declared in robots.Sitemaps)
            {
                var normalized = UrlNormalizer.NormalizeForCrawl(declared, site);
                if (normalized is null)
                {
                    robotsProblems.Add(new SitemapChildProblem(Truncate(declared, ReferenceChars)!, "The sitemap URL declared in robots.txt is not a valid URL."));
                }
                else if (visited.Add(normalized))
                {
                    level.Add(new Pending(normalized, null, SitemapDiscoverySources.RobotsTxt, 0));
                }
            }
        }
        foreach (var path in _options.CommonLocations)
        {
            var normalized = UrlNormalizer.NormalizeForCrawl(new Uri(site, path).ToString());
            if (normalized is not null && visited.Add(normalized))
            {
                level.Add(new Pending(normalized, null, SitemapDiscoverySources.CommonLocation, 0));
            }
        }

        using var gate = new SemaphoreSlim(Math.Max(1, _options.MaxConcurrency));
        var totalUrls = 0;

        while (level.Count > 0 && files.Count < _options.MaxSitemapFiles)
        {
            ct.ThrowIfCancellationRequested();
            var batch = level.Take(_options.MaxSitemapFiles - files.Count).ToList();
            if (batch.Count < level.Count)
            {
                _logger.LogWarning("Sitemap validation {RunId}: file limit {MaxFiles} reached, {Skipped} sitemap(s) not fetched", item.Id, _options.MaxSitemapFiles,
                    level.Count - batch.Count);
            }

            var fetched = await Task.WhenAll(batch.Select(p => BoundedAsync(gate, () => FetchAndParseAsync(p, inScope, pacer, ct), ct)));
            var next = new List<Pending>();
            foreach (var file in fetched)
            {
                if (!file.Recorded) continue;
                files.Add(file);
                byUrl[file.Url] = file;

                if (file.FetchFailed)
                {
                    var problem = new SitemapChildProblem(file.Url, $"The referenced sitemap could not be used: {file.FetchError}");
                    if (file.ParentUrl is not null && byUrl.TryGetValue(file.ParentUrl, out var parent)) parent.ChildProblems.Add(problem);
                    else if (file.DiscoverySource == SitemapDiscoverySources.RobotsTxt) robotsProblems.Add(problem);
                    continue;
                }

                var room = Math.Max(0, _options.MaxTotalUrls - totalUrls);
                if (file.Entries.Count > room)
                {
                    file.Entries.RemoveRange(room, file.Entries.Count - room);
                    file.Warnings.Add($"The total URL limit of {_options.MaxTotalUrls} was reached; the remaining URLs were ignored.");
                }
                totalUrls += file.Entries.Count;

                if (file.Type == SitemapFileTypes.Index && file.ParseError is null) ExpandChildren(file, byUrl, visited, inScope, next);
            }

            level = next;
            await _repo.UpdateProgressAsync(item.Id, "Downloading", files.Count, _clock.UtcNow, ct);
        }

        return files;
    }

    /// <summary>Validates the child references of an index and queues the usable ones. Invalid, out-of-scope, circular and too-deep references become SM-009
    /// evidence; a reference already queued elsewhere is skipped silently (it is processed once).</summary>
    private void ExpandChildren(SitemapFileRecord index, IReadOnlyDictionary<string, SitemapFileRecord> byUrl, HashSet<string> visited, Func<Uri, bool> inScope,
        List<Pending> next)
    {
        foreach (var raw in index.ChildReferences)
        {
            var normalized = UrlNormalizer.NormalizeForCrawl(raw);
            if (normalized is null || !Uri.TryCreate(normalized, UriKind.Absolute, out var uri))
            {
                index.ChildProblems.Add(new SitemapChildProblem(Truncate(raw, ReferenceChars) ?? string.Empty, "The child sitemap reference is not a valid absolute http(s) URL."));
                continue;
            }
            if (!inScope(uri))
            {
                index.ChildProblems.Add(new SitemapChildProblem(normalized, "The child sitemap is outside the website scope."));
                continue;
            }
            if (IsSelfOrAncestor(index, normalized, byUrl))
            {
                index.ChildProblems.Add(new SitemapChildProblem(normalized, "The child sitemap reference is circular (it points back to this index or one of its parents)."));
                continue;
            }
            if (index.Depth + 1 > _options.MaxDepth)
            {
                index.ChildProblems.Add(new SitemapChildProblem(normalized, $"The nesting limit of {_options.MaxDepth} level(s) was reached; the child sitemap was not followed."));
                continue;
            }
            if (visited.Add(normalized))
            {
                next.Add(new Pending(normalized, index.Url, SitemapDiscoverySources.SitemapIndex, index.Depth + 1));
            }
        }
    }

    private static bool IsSelfOrAncestor(SitemapFileRecord index, string url, IReadOnlyDictionary<string, SitemapFileRecord> byUrl)
    {
        var current = index;
        for (var guard = 0; current is not null && guard < 64; guard++)
        {
            if (string.Equals(current.Url, url, StringComparison.Ordinal)) return true;
            current = current.ParentUrl is not null && byUrl.TryGetValue(current.ParentUrl, out var parent) ? parent : null!;
        }
        return false;
    }

    private async Task<SitemapFileRecord> FetchAndParseAsync(Pending p, Func<Uri, bool> inScope, Pacer pacer, CancellationToken ct)
    {
        var probe = p.Source == SitemapDiscoverySources.CommonLocation;
        var file = new SitemapFileRecord
        {
            Url = p.Url, ParentUrl = p.ParentUrl, ParentKey = p.ParentUrl, DiscoverySource = p.Source, Depth = p.Depth, DiscoveredAt = _clock.UtcNow
        };

        var uri = new Uri(p.Url);
        if (uri.AbsolutePath.EndsWith(".gz", StringComparison.OrdinalIgnoreCase))
        {
            return Failed(file, "Compressed (.gz) sitemaps are not supported.", probe);
        }
        if (!inScope(uri))
        {
            return Failed(file, "The sitemap URL is outside the website scope.", probe);
        }

        var res = await FetchWithRetryAsync(p.Url, _options.MaxSitemapBytes, pacer, ct);
        file.HttpStatus = res.StatusCode;
        file.ContentType = res.ContentType;
        file.Bytes = res.ResponseBytes ?? (res.Text is null ? null : Encoding.UTF8.GetByteCount(res.Text));

        if (res.StatusCode is >= 200 and < 300 && Uri.TryCreate(res.FinalUrl, UriKind.Absolute, out var final) && !inScope(final))
        {
            // The fetcher validated every hop against the SSRF policy; the website scope is checked here on the destination.
            return Failed(file, "The sitemap redirected outside the website scope.", probe);
        }
        if (res.StatusCode is not (>= 200 and < 300) || res.Text is null)
        {
            var error = res.Error == "Resource is too large."
                ? $"The sitemap exceeds the maximum size of {_options.MaxSitemapBytes} bytes."
                : res.Error ?? (res.StatusCode is { } code ? $"HTTP {code}" : "No response.");
            return Failed(file, error, probe);
        }

        if (res.ContentType is not null && !_options.AllowedContentTypes.Contains(res.ContentType, StringComparer.OrdinalIgnoreCase))
        {
            file.Warnings.Add($"Unexpected content type '{Truncate(res.ContentType, 100)}'.");
        }

        // Design gap 7: keep the downloaded text (also when it does not parse, so the user can see why) for the Source XML view.
        if (_options.MaxStoredSourceChars > 0)
        {
            file.SourceTruncated = res.Text.Length > _options.MaxStoredSourceChars;
            file.SourceText = file.SourceTruncated ? res.Text[.._options.MaxStoredSourceChars] : res.Text;
        }

        var doc = SitemapXmlParser.Parse(res.Text, _options.MaxUrlsPerSitemap);
        if (doc.Error is not null)
        {
            // A missing common-location sitemap often answers with an HTML page (soft 404); that is "no sitemap", not invalid XML.
            if (probe && res.ContentType?.Contains("html", StringComparison.OrdinalIgnoreCase) == true)
            {
                file.Recorded = false;
                return file;
            }
            file.Type = SitemapFileTypes.Unknown;
            file.ParseError = doc.Error;
            file.ErrorLine = doc.ErrorLine;
            file.ErrorColumn = doc.ErrorColumn;
            return file;
        }

        file.Type = doc.IsIndex ? SitemapFileTypes.Index : SitemapFileTypes.UrlSet;
        if (doc.Truncated) file.Warnings.Add($"The file has more than {_options.MaxUrlsPerSitemap} entries; the rest was ignored.");
        if (doc.Entries.Count == 0) file.Warnings.Add("The sitemap contains no URLs.");

        if (doc.IsIndex)
        {
            file.ChildReferences.AddRange(doc.Entries.Select(e => e.Loc));
        }
        else
        {
            foreach (var entry in doc.Entries) file.Entries.Add(SitemapRuleEvaluator.BuildEntry(entry, inScope));
        }
        return file;
    }

    /// <summary>Marks the file failed. A missing common-location sitemap is normal and is not stored.</summary>
    private static SitemapFileRecord Failed(SitemapFileRecord file, string error, bool probe)
    {
        file.FetchFailed = true;
        file.FetchError = error;
        if (probe) file.Recorded = false;
        return file;
    }

    private async Task<FetchedText> FetchWithRetryAsync(string url, int maxBytes, Pacer pacer, CancellationToken ct)
    {
        for (var attempt = 0; ; attempt++)
        {
            ct.ThrowIfCancellationRequested();
            await pacer.WaitAsync(ct);
            var result = await FetchOnceAsync(url, maxBytes, ct);
            if (attempt >= _options.MaxRetries || !IsTransient(result)) return result;

            var delay = TimeSpan.FromMilliseconds(_options.RetryBackoffMilliseconds * Math.Pow(2, attempt));
            if (delay > TimeSpan.Zero) await Task.Delay(delay, ct);
        }
    }

    private async Task<FetchedText> FetchOnceAsync(string url, int maxBytes, CancellationToken ct)
    {
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(Math.Max(1, _options.RequestTimeoutSeconds)));
            return await _fetcher.FetchTextAsync(url, maxBytes, cts.Token);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return new FetchedText(url, null, null, "Timed out.", FetchErrorKind.Timeout);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Sitemap fetch failed");
            return new FetchedText(url, null, null, "Network error.", FetchErrorKind.Network);
        }
    }

    private static bool IsTransient(FetchedText r) =>
        r.ErrorKind is FetchErrorKind.Timeout or FetchErrorKind.Network || r.StatusCode is 408 or 429 or >= 500;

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

    /// <summary>Spaces requests of one run by a minimum interval (crawl rate limit), shared by all concurrent downloads.</summary>
    private sealed class Pacer
    {
        private readonly SemaphoreSlim _gate = new(1, 1);
        private readonly TimeSpan _interval;
        private DateTime _next = DateTime.MinValue;

        public Pacer(int intervalMilliseconds) => _interval = TimeSpan.FromMilliseconds(Math.Max(0, intervalMilliseconds));

        public async Task WaitAsync(CancellationToken ct)
        {
            await _gate.WaitAsync(ct);
            try
            {
                var wait = _next - DateTime.UtcNow;
                if (wait > TimeSpan.Zero) await Task.Delay(wait, ct);
                _next = DateTime.UtcNow + _interval;
            }
            finally
            {
                _gate.Release();
            }
        }
    }

    // ---- stage 3: persistence ----

    /// <summary>Upserts every file and its URLs (parents first, so children can reference them). A persistence failure marks only that file and the run
    /// CompletedWithErrors; the remaining files are still stored.</summary>
    private async Task<int> PersistFilesAsync(SitemapWorkItem item, IReadOnlyList<SitemapFileRecord> files, CancellationToken ct)
    {
        var idByUrl = new Dictionary<string, Guid>(StringComparer.Ordinal);
        var failures = 0;
        foreach (var f in files)
        {
            try
            {
                var now = _clock.UtcNow;
                Guid? parentId = f.ParentUrl is not null && idByUrl.TryGetValue(f.ParentUrl, out var pid) ? pid : null;
                var entries = f.Entries.Where(e => !e.IsDuplicate).ToList();
                var processing = f.FetchFailed ? SitemapProcessingStatuses.Failed
                    : f.ParseError is not null ? SitemapProcessingStatuses.CompletedWithErrors
                    : SitemapProcessingStatuses.Completed;
                var errorCode = f.FetchFailed ? "FETCH_FAILED" : f.ParseError is not null ? "INVALID_XML" : null;
                var message = f.FetchError ?? (f.ParseError is null ? (f.Warnings.Count > 0 ? string.Join(" ", f.Warnings) : null) : f.ParseError);

                f.Id = await _repo.UpsertAuditAsync(item.OrganizationId, item.WebsiteId, item.CrawlJobId, new SitemapAuditSave(
                    parentId, f.Url, f.Type, processing, f.ValidationStatus, f.DiscoverySource, f.DiscoveredAt, f.HttpStatus, f.ContentType, f.Bytes, null,
                    entries.Count, entries.Count,
                    entries.Count(e => e.ValidationStatus == SitemapValidationStatuses.Valid),
                    entries.Count(e => e.ValidationStatus == SitemapValidationStatuses.Warning),
                    entries.Count(e => e.ValidationStatus == SitemapValidationStatuses.Invalid),
                    f.FetchFailed || f.ParseError is not null ? 1 : 0, errorCode, Truncate(message, 2000), f.DiscoveredAt, now), now, ct);
                idByUrl[f.Url] = f.Id;
                await SaveSourceAsync(item, f, now, ct);

                if (entries.Count > 0)
                {
                    var rows = entries.Select(e => new SitemapUrlSave(f.Url, e.RawLoc, e.Normalized, SitemapHash.Hex(e.HashKey), e.LastModRaw, e.LastModifiedAt,
                        e.ChangeFrequency, e.Priority, e.ValidationStatus, e.CrawlStatusCode, e.ValidationStatus != SitemapValidationStatuses.Invalid, e.IsIndexable,
                        e.CanonicalUrl, e.CanonicalUrl is null ? null : SitemapHash.Hex(e.CanonicalUrl), e.CanonicalMatch, e.IsFoundInCrawl, e.LastCrawledAt,
                        e.IssueCount, e.Message, now)).ToList();
                    await _repo.UpsertUrlsAsync(item.OrganizationId, item.WebsiteId, f.Id, rows, now, ct);
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                failures++;
                _logger.LogError(ex, "Persisting sitemap file of crawl job {CrawlJobId} failed; other files continue", item.CrawlJobId);
            }
        }
        return failures;
    }

    /// <summary>Writes one rule's findings. A persistence failure marks only that rule Failed, never the whole run.</summary>
    private async Task<List<string>> PersistFindingsAsync(SitemapWorkItem item, SitemapEvaluation evaluation, IReadOnlyList<SitemapRuleDefinition> definitions,
        CancellationToken ct)
    {
        var failed = new List<string>();
        foreach (var def in definitions)
        {
            var hits = evaluation.Findings.Where(f => f.RuleCode == def.RuleCode).ToList();
            if (hits.Count == 0) continue;

            try
            {
                foreach (var f in hits)
                {
                    var url = Truncate(f.Url, UrlColumnChars) ?? string.Empty;
                    await _repo.UpsertFindingAsync(item.OrganizationId, item.WebsiteId, item.CrawlJobId, def.RuleCode, def.RuleVersion, (int)SeoCategory.Indexability,
                        (int)def.Severity, url, Truncate($"{f.Evidence} [sitemap: {f.SitemapUrl}]", EvidenceChars), def.RuleName,
                        SitemapRuleCatalog.Fingerprint(def.RuleCode, url, f.Key), ct);
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                failed.Add(def.RuleCode);
                _logger.LogError(ex, "Persisting findings of sitemap rule {RuleCode} failed for crawl job {CrawlJobId}", def.RuleCode, item.CrawlJobId);
            }
        }
        return failed;
    }

    private SitemapResults BuildResults(SitemapEvaluation evaluation, IReadOnlyList<SitemapRuleDefinition> definitions, IReadOnlyList<string> failed)
    {
        var rules = new List<SitemapRuleResult>();
        foreach (var def in definitions)
        {
            if (failed.Contains(def.RuleCode)) continue;
            var hits = evaluation.Findings.Where(f => f.RuleCode == def.RuleCode).ToList();
            if (hits.Count == 0) continue;

            var affected = hits.Take(Math.Max(1, _options.MaxAffectedPerRule))
                .Select(f => new SitemapAffected(f.Url, f.NormalizedUrl, f.SitemapUrl, f.File is { Id: var id } && id != Guid.Empty ? id : null,
                    Truncate(f.Evidence, SnapshotEvidenceChars)!))
                .ToList();
            rules.Add(new SitemapRuleResult(def.RuleCode, def.RuleName, def.Severity.ToString(), def.RuleVersion, def.Description, def.Recommendation, hits.Count, affected));
        }
        return new SitemapResults(evaluation.Comparison, rules, failed);
    }

    // ---- reads ----

    public async Task<SitemapSummaryDto> GetSummaryAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default)
    {
        await EnsureAuditAsync(organizationId, websiteId, crawlJobId, ct);
        var snap = await LoadSnapshotAsync(organizationId, websiteId, crawlJobId, ct);
        var active = await _repo.GetActiveAsync(organizationId, websiteId, crawlJobId, ct);
        var totals = await _repo.GetTotalsAsync(organizationId, websiteId, crawlJobId, ct);

        if (snap is null && totals.SitemapCount == 0)
        {
            return new SitemapSummaryDto(websiteId, crawlJobId, active?.Status ?? "NotEvaluated", null, null, 0, 0, 0, 0, 0, 0, 0, null, null, null,
                SitemapComparisonStates.NotEvaluated, 0, Array.Empty<string>());
        }

        var results = snap?.Results;
        var available = results?.Comparison.State == SitemapComparisonStates.Available;
        return new SitemapSummaryDto(websiteId, crawlJobId, active?.Status ?? snap?.Row.Status ?? "NotEvaluated", snap?.Row.CompletedAt, snap?.Row.RuleSetVersion,
            totals.SitemapCount, totals.IndexCount, totals.FileCount, totals.TotalUrls, totals.ValidUrls, totals.WarningUrls, totals.ErrorUrls,
            available ? totals.MatchedUrls : null, available ? totals.SitemapOnlyUrls : null, available ? results!.Comparison.CrawlOnly : null,
            results?.Comparison.State ?? SitemapComparisonStates.NotEvaluated, results?.Rules.Sum(r => r.AffectedUrls) ?? 0, results?.FailedRules ?? Array.Empty<string>());
    }

    public async Task<PagedResult<SitemapDto>> ListSitemapsAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, SitemapListFilter filter, int page, int pageSize,
        CancellationToken ct = default)
    {
        await EnsureAuditAsync(organizationId, websiteId, crawlJobId, ct);
        var req = new PageRequest { Page = page, PageSize = pageSize };
        var result = await _repo.ListAuditsAsync(organizationId, websiteId, crawlJobId, filter, req.Offset, req.PageSize, ct);
        return new PagedResult<SitemapDto>(result.Items.Select(ToSitemapDto).ToList(), req.Page, req.PageSize, result.TotalCount);
    }

    public async Task<SitemapDetailDto> GetSitemapAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, Guid sitemapId, CancellationToken ct = default)
    {
        await EnsureAuditAsync(organizationId, websiteId, crawlJobId, ct);
        var r = await _repo.GetAuditAsync(organizationId, websiteId, crawlJobId, sitemapId, ct) ?? throw new NotFoundException("Sitemap", sitemapId);
        return new SitemapDetailDto(r.Id, websiteId, crawlJobId, r.SitemapUrl, TypeName(r.SitemapType), r.ParentSitemapId, r.ParentSitemapUrl, StatusName(r), r.ProcessingStatus,
            r.HttpStatusCode, r.ContentType, r.FileSizeBytes, r.LastModified, r.DiscoverySource, r.DiscoveredAt, r.ProcessedAt, r.TotalUrls, r.ValidUrls, r.WarningCount,
            r.ErrorCount, r.ErrorMessage);
    }

    public async Task<SitemapSourceDto> GetSitemapSourceAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, Guid sitemapId, CancellationToken ct = default)
    {
        await EnsureAuditAsync(organizationId, websiteId, crawlJobId, ct);
        var r = await _repo.GetAuditAsync(organizationId, websiteId, crawlJobId, sitemapId, ct) ?? throw new NotFoundException("Sitemap", sitemapId);
        var source = await _repo.GetSourceAsync(organizationId, websiteId, sitemapId, ct);
        if (source is null)
        {
            var reason = r.ProcessingStatus == SitemapProcessingStatuses.Failed
                ? "The sitemap could not be downloaded, so there is no source to show."
                : "The source was not stored for this audit. Run the sitemap analysis again to keep it.";
            return new SitemapSourceDto(r.Id, r.SitemapUrl, false, null, false, null, r.FileSizeBytes, r.ContentType, reason);
        }
        return new SitemapSourceDto(r.Id, r.SitemapUrl, true, source.Content, source.Truncated, source.StoredChars, r.FileSizeBytes, r.ContentType, null);
    }

    /// <summary>Design gap 7: stores the file's downloaded text. Best-effort: a failure is logged and never fails the file or the run.</summary>
    private async Task SaveSourceAsync(SitemapWorkItem item, SitemapFileRecord f, DateTimeOffset now, CancellationToken ct)
    {
        if (f.SourceText is null) return;
        try
        {
            await _repo.SaveSourceAsync(item.OrganizationId, item.WebsiteId, f.Id, f.SourceText, f.SourceTruncated, now, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Storing the source of a sitemap file of crawl job {CrawlJobId} failed; the analysis continues", item.CrawlJobId);
        }
    }

    public async Task<PagedResult<SitemapUrlDto>> ListUrlsAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, Guid sitemapId, SitemapUrlFilter filter, int page,
        int pageSize, CancellationToken ct = default)
    {
        await EnsureAuditAsync(organizationId, websiteId, crawlJobId, ct);
        _ = await _repo.GetAuditAsync(organizationId, websiteId, crawlJobId, sitemapId, ct) ?? throw new NotFoundException("Sitemap", sitemapId);
        var req = new PageRequest { Page = page, PageSize = pageSize };
        var result = await _repo.ListUrlsAsync(organizationId, websiteId, crawlJobId, sitemapId, filter, req.Offset, req.PageSize, ct);
        return new PagedResult<SitemapUrlDto>(result.Items.Select(u => new SitemapUrlDto(u.Id, u.SitemapId, u.Url, u.NormalizedUrl, u.ValidationStatus, u.IndexabilityStatus,
            u.CanonicalUrl, u.CanonicalMatchStatus, u.CrawlStatusCode, u.IsFoundInCrawl, u.LastCrawledAt, u.IssueCount, u.ValidationMessage, u.LastModified,
            u.ChangeFrequency, u.Priority)).ToList(), req.Page, req.PageSize, result.TotalCount);
    }

    public async Task<PagedResult<SitemapIssueDto>> ListIssuesAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, SitemapIssueFilter filter, int page, int pageSize,
        CancellationToken ct = default)
    {
        await EnsureAuditAsync(organizationId, websiteId, crawlJobId, ct);
        var req = new PageRequest { Page = page, PageSize = pageSize };
        var snap = await LoadSnapshotAsync(organizationId, websiteId, crawlJobId, ct);
        if (snap is null) return new PagedResult<SitemapIssueDto>(Array.Empty<SitemapIssueDto>(), req.Page, req.PageSize, 0);

        var all = FilterAndSort(await BuildIssuesAsync(organizationId, websiteId, crawlJobId, snap.Value, ct), filter);
        return new PagedResult<SitemapIssueDto>(all.Skip(req.Offset).Take(req.PageSize).ToList(), req.Page, req.PageSize, all.Count);
    }

    public async Task<SitemapIssueDetailDto> GetIssueAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, Guid issueId, CancellationToken ct = default)
    {
        await EnsureAuditAsync(organizationId, websiteId, crawlJobId, ct);
        var snap = await LoadSnapshotAsync(organizationId, websiteId, crawlJobId, ct) ?? throw new NotFoundException("Sitemap issue", issueId);
        var rule = snap.Results.Rules.FirstOrDefault(r => StableId(crawlJobId, r.RuleCode) == issueId) ?? throw new NotFoundException("Sitemap issue", issueId);

        var dates = (await _repo.ListFindingDatesAsync(organizationId, websiteId, ct)).FirstOrDefault(d => d.RuleCode == rule.RuleCode);
        var issue = ToIssue(rule, crawlJobId, snap.Row, dates, await StatusViewAsync(organizationId, websiteId, crawlJobId, ct));
        var first = rule.Affected.FirstOrDefault();
        var affected = rule.Affected.Take(Math.Max(1, _options.DetailAffectedLimit)).Select(a => new SitemapAffectedDto(a.Url, a.NormalizedUrl, a.SitemapUrl, a.SitemapId, a.Evidence)).ToList();
        return new SitemapIssueDetailDto(issue, crawlJobId, rule.Description, first?.SitemapUrl, first?.Evidence, rule.Recommendation, rule.AffectedUrls, affected, snap.Row.CompletedAt);
    }

    public async Task<OnPageIssueStatusUpdateDto> UpdateIssueStatusAsync(Guid organizationId, Guid userId, Guid websiteId, Guid crawlJobId, Guid issueId,
        string status, CancellationToken ct = default)
    {
        await EnsureAuditAsync(organizationId, websiteId, crawlJobId, ct);
        // GAP-24: the GAP-18 unified status applies to the rule across the website; IgnoredThisRun is this audit's overlay. Resolved only follows a verification.
        var name = OnPageRuleStatus.Normalize(status);
        var snap = await LoadSnapshotAsync(organizationId, websiteId, crawlJobId, ct) ?? throw new NotFoundException("Sitemap issue", issueId);
        var rule = snap.Results.Rules.FirstOrDefault(r => StableId(crawlJobId, r.RuleCode) == issueId) ?? throw new NotFoundException("Sitemap issue", issueId);
        if (rule.AffectedUrls == 0) throw new ConflictException("This issue affects no URL in this audit, so there is nothing to update.");

        var view = await StatusViewAsync(organizationId, websiteId, crawlJobId, ct);
        var changed = await OnPageRuleStatus.ApplyAsync(_issueStatus, _runStatuses, view, organizationId, userId, websiteId, crawlJobId,
            AuditIssueModules.Sitemaps, rule.RuleCode, name, ct);

        // Structured, PII-free audit trail of the change (the actor is the authenticated caller of this organization's request).
        _logger.LogInformation("Sitemap issue {RuleCode} set to {Status} for website {WebsiteId} ({Findings} finding(s)) in organization {OrganizationId}",
            rule.RuleCode, name, websiteId, changed, organizationId);
        return new OnPageIssueStatusUpdateDto(issueId, rule.RuleCode, name, changed);
    }

    /// <summary>GAP-24: the website-wide rule statuses and this audit's overlays.</summary>
    private async Task<RuleStatusView> StatusViewAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct) =>
        await OnPageRuleStatus.LoadAsync(await _repo.ListRuleStatusesAsync(organizationId, websiteId, ct), _runStatuses, organizationId, websiteId, crawlJobId,
            AuditIssueModules.Sitemaps, ct);

    public async Task<SitemapComparisonDto> GetComparisonAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default)
    {
        await EnsureAuditAsync(organizationId, websiteId, crawlJobId, ct);
        var snap = await LoadSnapshotAsync(organizationId, websiteId, crawlJobId, ct);
        if (snap is null)
        {
            return new SitemapComparisonDto(websiteId, crawlJobId, SitemapComparisonStates.NotEvaluated, null, 0, 0, 0, 0, null, null, null, null, null);
        }

        var c = snap.Value.Results.Comparison;
        var available = c.State == SitemapComparisonStates.Available;
        return new SitemapComparisonDto(websiteId, crawlJobId, c.State, snap.Value.Row.CompletedAt, c.TotalSitemapUrls, c.ValidUrls, c.WarningUrls, c.ErrorUrls,
            available ? c.MatchedWithCrawl : null, available ? c.SitemapOnly : null, available ? c.CrawlOnly : null, available ? c.CanonicalConflicts : null,
            available ? c.NoindexUrls : null);
    }

    // ---- export (GAP-06) ----

    /// <summary>URL rows read per repository call while streaming; the same SQL, filters and order as the URL list, never one whole dataset in memory.</summary>
    private const int ExportBatch = 500;

    public async Task<SitemapExportDto> PrepareExportAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, string scope, Guid? sitemapId,
        SitemapIssueFilter issueFilter, SitemapUrlFilter urlFilter, CancellationToken ct = default)
    {
        var canonicalScope = SitemapExportScopes.All.FirstOrDefault(s => s.Equals(scope, StringComparison.OrdinalIgnoreCase))
                             ?? throw Invalid("scope", "Scope must be issues or urls.");
        await EnsureAuditAsync(organizationId, websiteId, crawlJobId, ct);

        if (canonicalScope == SitemapExportScopes.Issues)
        {
            var snap = await LoadSnapshotAsync(organizationId, websiteId, crawlJobId, ct)
                       ?? throw new ConflictException("Run the sitemap validation for this audit before exporting.");
            var issues = FilterAndSort(await BuildIssuesAsync(organizationId, websiteId, crawlJobId, snap, ct), issueFilter);
            return new SitemapExportDto(FileName(canonicalScope, snap.Row.CompletedAt ?? _clock.UtcNow), (stream, token) => WriteCsvAsync(stream,
                "Rule Code,Rule Name,Severity,Affected URLs,Sample Evidence,Recommendation,First Detected,Last Detected,Rule Version,Status",
                ToAsync(issues.Select(i => string.Join(',', Cell(i.RuleCode), Cell(i.RuleName), Cell(i.Severity), i.AffectedUrls.ToString(), Cell(i.SampleEvidence),
                    Cell(i.Recommendation), Cell(i.FirstDetectedAt?.ToString("O")), Cell(i.LastDetectedAt?.ToString("O")), Cell(i.RuleVersion), Cell(i.Status)))), token));
        }

        var id = sitemapId ?? throw Invalid("sitemapId", "sitemapId is required for the urls export.");
        _ = await _repo.GetAuditAsync(organizationId, websiteId, crawlJobId, id, ct) ?? throw new NotFoundException("Sitemap", id);
        return new SitemapExportDto(FileName(canonicalScope, _clock.UtcNow), (stream, token) => WriteCsvAsync(stream,
            "URL,Normalized URL,Validation Status,Indexability,Canonical URL,Canonical Match,Crawl Status Code,Found In Crawl,Last Crawled,Issues,Validation Message,Last Modified,Change Frequency,Priority",
            UrlLinesAsync(organizationId, websiteId, crawlJobId, id, urlFilter, token), token));
    }

    /// <summary>Offset batches over the URL list query (ordered by the sort key, then id, so batches never overlap).</summary>
    private async IAsyncEnumerable<string> UrlLinesAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, Guid sitemapId, SitemapUrlFilter filter,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct)
    {
        for (var offset = 0; ; offset += ExportBatch)
        {
            var batch = await _repo.ListUrlsAsync(organizationId, websiteId, crawlJobId, sitemapId, filter, offset, ExportBatch, ct);
            foreach (var u in batch.Items)
            {
                yield return string.Join(',', Cell(u.Url), Cell(u.NormalizedUrl), Cell(u.ValidationStatus), Cell(u.IndexabilityStatus), Cell(u.CanonicalUrl),
                    Cell(u.CanonicalMatchStatus), u.CrawlStatusCode?.ToString() ?? string.Empty, u.IsFoundInCrawl is null ? string.Empty : u.IsFoundInCrawl.Value ? "Yes" : "No",
                    Cell(u.LastCrawledAt?.ToString("O")), u.IssueCount.ToString(), Cell(u.ValidationMessage), Cell(u.LastModified?.ToString("O")), Cell(u.ChangeFrequency),
                    u.Priority?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty);
            }
            if (batch.Items.Count < ExportBatch) yield break;
        }
    }

    private static async IAsyncEnumerable<string> ToAsync(IEnumerable<string> lines)
    {
        foreach (var line in lines) yield return line;
        await Task.CompletedTask;
    }

    private static string FileName(string scope, DateTimeOffset at) => $"sitemap-{scope}-{at:yyyyMMdd}.csv";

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

    private static ValidationException Invalid(string field, string message) =>
        new(new Dictionary<string, string[]> { [field] = new[] { message } });

    // ---- mapping and helpers ----

    private static SitemapDto ToSitemapDto(SitemapAuditRow r) =>
        new(r.Id, r.SitemapUrl, TypeName(r.SitemapType), r.ParentSitemapId, r.ParentSitemapUrl, r.TotalUrls, StatusName(r), r.LastModified, r.FileSizeBytes, r.DiscoverySource);

    private static string TypeName(string type) => type == SitemapFileTypes.Index ? "SitemapIndex" : "Sitemap";

    /// <summary>Rows written before this story's columns existed have no validation status; they fall back to their processing status.</summary>
    private static string StatusName(SitemapAuditRow r) =>
        r.ValidationStatus ?? (r.ProcessingStatus == SitemapProcessingStatuses.Failed ? SitemapValidationStatuses.Failed
            : r.ProcessingStatus == SitemapProcessingStatuses.CompletedWithErrors ? SitemapValidationStatuses.Invalid : SitemapValidationStatuses.Valid);

    private static SitemapIssueDto ToIssue(SitemapRuleResult r, Guid crawlJobId, SitemapRunRow row, SitemapFindingDateRow? dates, RuleStatusView statuses)
    {
        var first = r.Affected.FirstOrDefault();
        var sample = first is null ? null : $"{r.AffectedUrls} URL(s), e.g. {first.Url}: {first.Evidence}";
        var firstDetected = dates is null ? row.CompletedAt : (row.CompletedAt is { } c && c < dates.FirstSeenAt ? c : dates.FirstSeenAt);
        return new SitemapIssueDto(StableId(crawlJobId, r.RuleCode), r.RuleCode, r.RuleName, r.Severity, r.RuleVersion, r.AffectedUrls, sample, r.Recommendation,
            firstDetected, row.CompletedAt, statuses.For(r.RuleCode, r.AffectedUrls));
    }

    private async Task<IReadOnlyList<SitemapIssueDto>> BuildIssuesAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, (SitemapRunRow Row, SitemapResults Results) snap,
        CancellationToken ct)
    {
        var dates = (await _repo.ListFindingDatesAsync(organizationId, websiteId, ct)).GroupBy(d => d.RuleCode).ToDictionary(g => g.Key, g => g.First());
        var statuses = await StatusViewAsync(organizationId, websiteId, crawlJobId, ct);
        return snap.Results.Rules.Select(r => ToIssue(r, crawlJobId, snap.Row, dates.GetValueOrDefault(r.RuleCode), statuses)).ToList();
    }

    private static IReadOnlyList<SitemapIssueDto> FilterAndSort(IReadOnlyList<SitemapIssueDto> issues, SitemapIssueFilter f)
    {
        var q = issues.AsEnumerable();
        if (!string.IsNullOrWhiteSpace(f.Search))
        {
            var s = f.Search.Trim();
            q = q.Where(i => i.RuleCode.Contains(s, StringComparison.OrdinalIgnoreCase) || i.RuleName.Contains(s, StringComparison.OrdinalIgnoreCase)
                             || (i.SampleEvidence?.Contains(s, StringComparison.OrdinalIgnoreCase) ?? false));
        }
        if (!IsAll(f.Severity)) q = q.Where(i => string.Equals(i.Severity, f.Severity, StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(f.RuleCode)) q = q.Where(i => string.Equals(i.RuleCode, f.RuleCode.Trim(), StringComparison.OrdinalIgnoreCase));

        var desc = f.Descending;
        IOrderedEnumerable<SitemapIssueDto> ordered = f.SortBy?.ToLowerInvariant() switch
        {
            "rulecode" => desc ? q.OrderByDescending(i => i.RuleCode, StringComparer.Ordinal) : q.OrderBy(i => i.RuleCode, StringComparer.Ordinal),
            "affectedurls" => desc ? q.OrderByDescending(i => i.AffectedUrls) : q.OrderBy(i => i.AffectedUrls),
            "severity" => desc ? q.OrderByDescending(i => SeverityRank(i.Severity)) : q.OrderBy(i => SeverityRank(i.Severity)),
            _ => q.OrderByDescending(i => SeverityRank(i.Severity)).ThenByDescending(i => i.AffectedUrls)
        };
        return ordered.ThenBy(i => i.RuleCode, StringComparer.Ordinal).ToList();
    }

    private async Task<(SitemapRunRow Row, SitemapResults Results)?> LoadSnapshotAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct)
    {
        var row = await _repo.GetLatestCompletedAsync(organizationId, websiteId, crawlJobId, ct);
        return row is null ? null : (row, ParseResults(row));
    }

    private static SitemapResults ParseResults(SitemapRunRow row)
    {
        var empty = new SitemapResults(new SitemapComparisonStats(SitemapComparisonStates.NotEvaluated, 0, 0, 0, 0, 0, 0, 0, 0, 0), Array.Empty<SitemapRuleResult>(), Array.Empty<string>());
        if (string.IsNullOrWhiteSpace(row.ResultsJson)) return empty;
        try
        {
            return JsonSerializer.Deserialize<SitemapResults>(row.ResultsJson, Json) ?? empty;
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

    private static bool HostMatches(string host, string domain)
    {
        var d = domain.Trim().ToLowerInvariant();
        var h = host.ToLowerInvariant();
        return d.Length > 0 && (h == d || h.EndsWith("." + d, StringComparison.Ordinal));
    }

    private static string? Truncate(string? value, int max) => value is not null && value.Length > max ? value[..max] : value;

    private static bool IsAll(string? v) => string.IsNullOrWhiteSpace(v) || v.Equals("All", StringComparison.OrdinalIgnoreCase);

    private static int SeverityRank(string severity) => Enum.TryParse<SeoSeverity>(severity, true, out var s) ? (int)s : -1;

    /// <summary>Stable per audit and rule, so an issue link survives a rerun of the same audit.</summary>
    internal static Guid StableId(Guid crawlJobId, string ruleCode) =>
        new(MD5.HashData(Encoding.UTF8.GetBytes($"sitemap|{crawlJobId:N}|{ruleCode}")));

    private async Task<CrawlJobRow> EnsureAuditAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct)
    {
        _ = await _websites.GetAsync(organizationId, websiteId, ct) ?? throw new NotFoundException("Website", websiteId);
        var job = await _runs.GetDetailAsync(organizationId, crawlJobId, ct);
        if (job is null || job.WebsiteId != websiteId)
        {
            throw new NotFoundException("Audit", crawlJobId);
        }
        return job;
    }
}
