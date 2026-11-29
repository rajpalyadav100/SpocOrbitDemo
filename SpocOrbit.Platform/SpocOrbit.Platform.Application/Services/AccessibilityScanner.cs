using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using SpocOrbit.Platform.Application.Accessibility;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Crawling;
using SpocOrbit.Platform.Application.Models.Accessibility;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Domain.Constants;
using SpocOrbit.Platform.Domain.Enum;
using Microsoft.Extensions.Logging;

namespace SpocOrbit.Platform.Application.Services;

/// <summary>Runs axe-core against a live page (via Playwright), sanitizes and maps the result, and persists
/// findings plus the page's scan status. Never throws: a scan failure (browser crash, timeout, bad result) is
/// recorded on the page as an <c>A11Y_*</c> error code and the crawl job continues — accessibility scanning is
/// best-effort, additive to the crawl (BE-A11Y-001 failure isolation).</summary>
public sealed class AccessibilityScanner : IAccessibilityScanner
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly IBrowserPageRenderer _renderer;
    private readonly IAccessibilityFindingRepository _findings;
    private readonly IAccessibilityRuleCatalog _rules;
    private readonly IAccessibilityPageRepository _pages;
    private readonly IEntitlementService _entitlements;
    private readonly IWebsiteRepository _websites;
    private readonly IClock _clock;
    private readonly AccessibilityOptions _options;
    private readonly CrawlerOptions _crawlerOptions;
    private readonly ILogger<AccessibilityScanner> _logger;

    // Evaluated once per crawl job (BE-A11Y-001): entitlement and website verification do not change mid-crawl.
    private readonly ConcurrentDictionary<(Guid Org, Guid Job), bool> _entitledByJob = new();
    private readonly ConcurrentDictionary<(Guid Website, Guid Job), bool> _verifiedByJob = new();

    public AccessibilityScanner(IBrowserPageRenderer renderer, IAccessibilityFindingRepository findings,
        IAccessibilityRuleCatalog rules, IAccessibilityPageRepository pages, IEntitlementService entitlements,
        IWebsiteRepository websites, IClock clock, AccessibilityOptions options, CrawlerOptions crawlerOptions,
        ILogger<AccessibilityScanner> logger)
    {
        _renderer = renderer;
        _findings = findings;
        _rules = rules;
        _pages = pages;
        _entitlements = entitlements;
        _websites = websites;
        _clock = clock;
        _options = options;
        _crawlerOptions = crawlerOptions;
        _logger = logger;
    }

    public async Task ScanPageAsync(Guid organizationId, Guid websiteId, Guid? crawlJobId, string url,
        Guid? crawlPageId = null, int depth = 0, CancellationToken ct = default)
    {
        if (!_crawlerOptions.RenderEnabled)
        {
            // No browser available on this host — skip quietly.
            return;
        }

        var sw = Stopwatch.StartNew();
        var outcome = await ScanCoreAsync(organizationId, websiteId, crawlJobId, url, depth, ct);
        sw.Stop();

        A11yMetrics.RecordScan(sw.ElapsedMilliseconds, websiteId, outcome.Status);
        if (outcome.ErrorCode is not null)
        {
            A11yMetrics.RecordFailure(outcome.ErrorCode);
            _logger.LogWarning("A11yScanFailed for website {WebsiteId} job {CrawlJobId} page {CrawlPageId}: {ErrorCode} after {Elapsed}ms",
                websiteId, crawlJobId, crawlPageId, outcome.ErrorCode, sw.ElapsedMilliseconds);
        }
        else
        {
            _logger.LogInformation(
                "A11yScanCompleted for website {WebsiteId} job {CrawlJobId} page {CrawlPageId}: {Status}, {Automated} automated and {Review} review finding(s) in {Elapsed}ms",
                websiteId, crawlJobId, crawlPageId, outcome.Status, outcome.Automated, outcome.NeedsReview, sw.ElapsedMilliseconds);
        }

        if (crawlPageId is { } pageId)
        {
            await SaveStatusAsync(pageId, outcome.Status, (int)sw.ElapsedMilliseconds, outcome.Automated, outcome.NeedsReview,
                outcome.ErrorCode, outcome.AxeVersion, ct);
        }
    }

    public Task RecordSkippedAsync(Guid crawlPageId, string status, CancellationToken ct = default) =>
        SaveStatusAsync(crawlPageId, status, null, null, null, null, null, ct);

    private async Task<ScanOutcome> ScanCoreAsync(Guid organizationId, Guid websiteId, Guid? crawlJobId, string url,
        int depth, CancellationToken ct)
    {
        try
        {
            if (!_options.Enabled) return ScanOutcome.Skipped(A11yScanStatus.SkippedDisabled);

            var jobKey = crawlJobId ?? Guid.Empty;
            if (!_entitledByJob.TryGetValue((organizationId, jobKey), out var entitled))
            {
                entitled = await _entitlements.IsFeatureEnabledAsync(organizationId, FeatureCodes.AccessibilityScan, ct);
                _entitledByJob[(organizationId, jobKey)] = entitled;
            }

            if (!entitled) return ScanOutcome.Skipped(A11yScanStatus.SkippedNotEntitled);

            if (!_verifiedByJob.TryGetValue((websiteId, jobKey), out var verified))
            {
                var website = await _websites.GetAsync(organizationId, websiteId, ct);
                verified = website?.VerificationStatus == (int)WebsiteVerificationStatus.Verified;
                _verifiedByJob[(websiteId, jobKey)] = verified;
            }

            // Restricted monitoring (DG-WEB-002): an unverified site only gets its start URL scanned.
            if (!verified && depth > 0) return ScanOutcome.Skipped(A11yScanStatus.SkippedUnverified);

            var ruleSet = await _rules.GetAsync(ct);
            var runOptions = new AxeRunOptions(_options.Tags, ruleSet.DisabledAxeRuleIds, _options.IncludeIncomplete,
                TimeSpan.FromSeconds(Math.Max(1, _options.PageTimeoutSeconds)), _options.ExpectedAxeVersion);

            var json = await _renderer.RunAccessibilityScanAsync(url, runOptions, ct);

            if (Encoding.UTF8.GetByteCount(json) > _options.MaxResultBytes)
                throw new AccessibilityScanException(A11yErrorCodes.ResultTooLarge, "axe result exceeded the size limit.");

            AxeRunResult? result;
            try
            {
                result = JsonSerializer.Deserialize<AxeRunResult>(json, JsonOptions);
            }
            catch (JsonException ex)
            {
                throw new AccessibilityScanException(A11yErrorCodes.ResultInvalid, "axe result was not valid JSON.", ex);
            }

            if (result is null)
                throw new AccessibilityScanException(A11yErrorCodes.ResultInvalid, "axe result was empty.");

            var axeVersion = result.TestEngine?.Version ?? _options.ExpectedAxeVersion;
            var normalizedUrl = UrlNormalizer.Normalize(url) ?? url;
            var mapped = AxeResultMapper.Map(result, websiteId, normalizedUrl, axeVersion, ruleSet, _options);

            foreach (var (reason, count) in mapped.Dropped) A11yMetrics.RecordDropped(reason, count);
            foreach (var axeRuleId in mapped.UnmappedRuleIds)
            {
                A11yMetrics.RecordUnmapped(axeRuleId);
                _logger.LogWarning("A11yUnmappedRule {AxeRuleId} for website {WebsiteId}", axeRuleId, websiteId);
            }

            foreach (var draft in mapped.Drafts)
            {
                await _findings.UpsertAsync(organizationId, websiteId, crawlJobId, draft, ct);
                A11yMetrics.RecordFindingWritten(((A11ySeverity)draft.Severity).ToString(), draft.ReviewType);
            }

            if (crawlJobId is { } jobId)
            {
                await _findings.DeleteStaleForPageAsync(organizationId, websiteId, jobId, normalizedUrl,
                    mapped.Drafts.Select(d => d.Fingerprint).ToList(), ct);
            }

            return new ScanOutcome(A11yScanStatus.Scanned, null, axeVersion,
                mapped.Drafts.Count(d => d.ReviewType == A11yReviewType.Automated),
                mapped.Drafts.Count(d => d.ReviewType == A11yReviewType.NeedsReview));
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw; // host shutting down
        }
        catch (AccessibilityScanException ex)
        {
            return ScanOutcome.Failed(ex.ErrorCode);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "A11yScanUnexpected for website {WebsiteId}", websiteId);
            return ScanOutcome.Failed(A11yErrorCodes.Unexpected);
        }
    }

    private async Task SaveStatusAsync(Guid crawlPageId, string status, int? durationMs, int? violations, int? incomplete,
        string? errorCode, string? axeVersion, CancellationToken ct)
    {
        try
        {
            await _pages.SetScanResultAsync(crawlPageId, status, durationMs, violations, incomplete, errorCode, axeVersion,
                _clock.UtcNow, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not record accessibility scan status for page {CrawlPageId}", crawlPageId);
        }
    }

    private sealed record ScanOutcome(string Status, string? ErrorCode, string? AxeVersion, int Automated, int NeedsReview)
    {
        public static ScanOutcome Skipped(string status) => new(status, null, null, 0, 0);
        public static ScanOutcome Failed(string errorCode) => new(A11yScanStatus.Failed, errorCode, null, 0, 0);
    }
}
