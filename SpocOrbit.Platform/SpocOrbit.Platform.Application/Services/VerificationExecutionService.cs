using System.Text;
using System.Text.Json;
using SpocOrbit.Platform.Application.Accessibility;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Crawling;
using SpocOrbit.Platform.Application.Models.Accessibility;
using SpocOrbit.Platform.Application.Models.Crawl;
using SpocOrbit.Platform.Application.Models.Seo;
using SpocOrbit.Platform.Application.Models.Verification;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Application.Seo;
using SpocOrbit.Platform.Application.Verification;
using SpocOrbit.Platform.Domain.Enum;
using Microsoft.Extensions.Logging;

namespace SpocOrbit.Platform.Application.Services;

/// <summary>BE-FIX-002: executes one claimed verification run. The re-check itself never touches findings or the database —
/// it only produces a <see cref="CheckResult"/>, which <see cref="IProblemResolutionService"/> then applies. Page fetches go
/// through <see cref="IPageFetcherResolver"/> (SsrfGuard on every hop); axe runs through the shared browser renderer.</summary>
public sealed class VerificationExecutionService : IVerificationExecutionService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly IWebsiteRepository _websites;
    private readonly IPageFetcherResolver _fetchers;
    private readonly ISeoRuleEngine _seoRules;
    private readonly IBrowserPageRenderer _renderer;
    private readonly IAccessibilityRuleCatalog _a11yRules;
    private readonly AccessibilityOptions _a11yOptions;
    private readonly IVerificationRunRepository _runs;
    private readonly IProblemResolutionService _resolution;
    private readonly VerificationOptions _options;
    private readonly ILogger<VerificationExecutionService> _logger;

    public VerificationExecutionService(IWebsiteRepository websites, IPageFetcherResolver fetchers, ISeoRuleEngine seoRules,
        IBrowserPageRenderer renderer, IAccessibilityRuleCatalog a11yRules, AccessibilityOptions a11yOptions,
        IVerificationRunRepository runs, IProblemResolutionService resolution, VerificationOptions options,
        ILogger<VerificationExecutionService> logger)
    {
        _websites = websites;
        _fetchers = fetchers;
        _seoRules = seoRules;
        _renderer = renderer;
        _a11yRules = a11yRules;
        _a11yOptions = a11yOptions;
        _runs = runs;
        _resolution = resolution;
        _options = options;
        _logger = logger;
    }

    /// <summary>The outcome of one re-check. <see cref="Transient"/> results are retried while attempts remain.</summary>
    internal sealed record CheckResult(string Outcome, string? Reason, string Message, bool Transient = false, string? CacheHint = null,
        int? StatusCode = null, bool? StillDetected = null);

    public async Task ExecuteAsync(VerificationRunRow run, CancellationToken ct = default)
    {
        CheckResult result;
        try
        {
            using var budget = CancellationTokenSource.CreateLinkedTokenSource(ct);
            budget.CancelAfter(TimeSpan.FromSeconds(Math.Max(10, _options.LeaseSeconds - 10)));
            result = await CheckAsync(run, budget.Token, ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw; // host shutting down: the lease lapses and the run is claimed again
        }
        catch (OperationCanceledException)
        {
            result = new CheckResult(RunOutcome.Inconclusive, VerificationReason.Timeout, "The re-check took too long.", Transient: true);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Verification {RunId} ({Strategy}) failed to run", run.Id, run.Strategy);
            result = new CheckResult(RunOutcome.Inconclusive, VerificationReason.RuleError, "The re-check couldn't be completed.", Transient: true);
        }

        if (result.Outcome == RunOutcome.Inconclusive && result.Transient && run.Attempt < run.MaxAttempts)
        {
            if (await _runs.RequeueAsync(run.Id, run.Attempt, ct).ConfigureAwait(false))
            {
                VerificationMetrics.RecordRetried(run.Strategy);
                return;
            }
        }

        if (result.CacheHint is not null) VerificationMetrics.RecordCacheHint(run.Strategy);

        await _runs.UpdatePhaseAsync(run.Id, run.Attempt, VerificationPhase.Comparing, Lease, DateTimeOffset.UtcNow, ct).ConfigureAwait(false);
        await _resolution.ApplyRunResultAsync(run, result.Outcome, result.Reason, result.Message, AfterSnapshot(run, result),
            result.CacheHint, ct).ConfigureAwait(false);
    }

    private TimeSpan Lease => TimeSpan.FromSeconds(Math.Max(10, _options.LeaseSeconds));

    private async Task<CheckResult> CheckAsync(VerificationRunRow run, CancellationToken ct, CancellationToken hostCt)
    {
        var website = await _websites.GetAsync(run.OrganizationId, run.WebsiteId, hostCt).ConfigureAwait(false);
        var notAllowed = website is null ? "The website no longer exists." : VerificationService.PageNotAllowedReason(website, run.Url);
        if (notAllowed is not null)
            return new CheckResult(RunOutcome.Inconclusive, VerificationReason.WebsiteNotAllowed, notAllowed);

        return run.Strategy switch
        {
            VerificationStrategy.PageRule => await CheckPageRuleAsync(run, website!, ct, hostCt).ConfigureAwait(false),
            VerificationStrategy.AxeRule => await CheckAxeRuleAsync(run, ct, hostCt).ConfigureAwait(false),
            _ => new CheckResult(RunOutcome.Inconclusive, VerificationReason.RuleError, "This rule can't be re-checked automatically.")
        };
    }

    // ---------------- PageRule: SEO rules evaluated on one freshly fetched page ----------------

    private async Task<CheckResult> CheckPageRuleAsync(VerificationRunRow run, Models.Websites.WebsiteRow website, CancellationToken ct,
        CancellationToken hostCt)
    {
        if (!await _runs.UpdatePhaseAsync(run.Id, run.Attempt, VerificationPhase.FetchingPage, Lease, DateTimeOffset.UtcNow, hostCt))
            return Abandoned();

        var page = await _fetchers.Resolve((WebsiteRenderMode)website.RenderMode).FetchAsync(run.Url, ct).ConfigureAwait(false);

        var cacheHint = CacheHint(page);
        var brokenPageRule = run.RuleCode == "SEO_BROKEN_PAGE"; // for this rule an error status is the thing being checked

        if (page.Error is not null)
        {
            var timedOut = page.Error.Contains("Timed out", StringComparison.OrdinalIgnoreCase);
            return new CheckResult(RunOutcome.Inconclusive, timedOut ? VerificationReason.Timeout : VerificationReason.PageFetchFailed,
                "The page couldn't be fetched.", Transient: true);
        }

        if (page.StatusCode is 401 or 403 or 429)
            return new CheckResult(RunOutcome.Inconclusive, VerificationReason.BlockedBySite, "The site refused the re-check request.",
                StatusCode: page.StatusCode);

        if (page.StatusCode is null)
            return new CheckResult(RunOutcome.Inconclusive, VerificationReason.PageFetchFailed, "The page returned no response.", Transient: true);

        if (!brokenPageRule && page.StatusCode >= 400)
            return new CheckResult(RunOutcome.Inconclusive, VerificationReason.PageStatusError,
                $"The page returned HTTP {page.StatusCode}.", Transient: page.StatusCode >= 500, StatusCode: page.StatusCode);

        if (Uri.TryCreate(page.FinalUrl, UriKind.Absolute, out var finalUri) && Uri.TryCreate(website.Url, UriKind.Absolute, out var root)
            && !VerificationService.SameSite(finalUri.Host, root.Host))
            return new CheckResult(RunOutcome.Inconclusive, VerificationReason.PageRedirectedOffDomain,
                "The page now redirects to a different site.", StatusCode: page.StatusCode);

        if (!await _runs.UpdatePhaseAsync(run.Id, run.Attempt, VerificationPhase.RunningRule, Lease, DateTimeOffset.UtcNow, hostCt))
            return Abandoned();

        var rootUri = Uri.TryCreate(website.Url, UriKind.Absolute, out var r) ? r : new Uri(run.Url);
        var findings = _seoRules.Evaluate(new SeoPageContext(run.Url, page.FinalUrl, page.StatusCode, page.Html, rootUri));
        // GAP-05: compare by owning check, so a META-001 finding is re-checked by the crawl-time title rule and an old SEO_* finding
        // still verifies against the rule that now reports it under the owner code.
        var owner = SeoRuleOwnership.OwnerOf(run.RuleCode);
        var stillDetected = findings.Any(f => SeoRuleOwnership.OwnerOf(f.RuleCode) == owner);

        return stillDetected
            ? new CheckResult(RunOutcome.Failed, VerificationReason.StillDetected, "The rule still finds this problem on the live page.",
                CacheHint: cacheHint, StatusCode: page.StatusCode, StillDetected: true)
            : new CheckResult(RunOutcome.Passed, null,
                cacheHint is null ? "The rule no longer finds this problem on the live page."
                                  : "The rule no longer finds this problem, but the page may be served from a cache.",
                CacheHint: cacheHint, StatusCode: page.StatusCode, StillDetected: false);
    }

    /// <summary>Hint that a CDN or proxy served a stored copy (Age above zero, or a HIT in cf-cache-status / x-cache).</summary>
    internal static string? CacheHint(FetchedPage page)
    {
        if (page.Headers is null) return null;

        if (page.Headers.TryGetValue("Age", out var age) && int.TryParse(age, out var seconds) && seconds > 0)
            return $"Age:{seconds}";
        if (page.Headers.TryGetValue("cf-cache-status", out var cf) && cf.Contains("HIT", StringComparison.OrdinalIgnoreCase))
            return $"cf-cache-status:{cf}";
        if (page.Headers.TryGetValue("x-cache", out var xc) && xc.Contains("HIT", StringComparison.OrdinalIgnoreCase))
            return $"x-cache:{xc}";
        return null;
    }

    // ---------------- AxeRule: accessibility ----------------

    private async Task<CheckResult> CheckAxeRuleAsync(VerificationRunRow run, CancellationToken ct, CancellationToken hostCt)
    {
        if (!await _runs.UpdatePhaseAsync(run.Id, run.Attempt, VerificationPhase.RunningRule, Lease, DateTimeOffset.UtcNow, hostCt))
            return Abandoned();

        var ruleSet = await _a11yRules.GetAsync(ct).ConfigureAwait(false);
        var options = new AxeRunOptions(_a11yOptions.Tags, ruleSet.DisabledAxeRuleIds, true,
            TimeSpan.FromSeconds(Math.Max(1, _a11yOptions.PageTimeoutSeconds)), _a11yOptions.ExpectedAxeVersion);

        string json;
        try
        {
            json = await _renderer.RunAccessibilityScanAsync(run.Url, options, ct).ConfigureAwait(false);
        }
        catch (AccessibilityScanException ex)
        {
            var timedOut = ex.ErrorCode == A11yErrorCodes.Timeout;
            return new CheckResult(RunOutcome.Inconclusive, timedOut ? VerificationReason.Timeout : VerificationReason.RenderFailed,
                "The page couldn't be rendered for the accessibility check.", Transient: true);
        }

        if (Encoding.UTF8.GetByteCount(json) > _a11yOptions.MaxResultBytes)
            return new CheckResult(RunOutcome.Inconclusive, VerificationReason.RuleError, "The accessibility result was too large to read.");

        AxeRunResult? result;
        try { result = JsonSerializer.Deserialize<AxeRunResult>(json, JsonOptions); }
        catch (JsonException) { result = null; }
        if (result is null)
            return new CheckResult(RunOutcome.Inconclusive, VerificationReason.RuleError, "The accessibility result couldn't be read.", Transient: true);

        if (!await _runs.UpdatePhaseAsync(run.Id, run.Attempt, VerificationPhase.Comparing, Lease, DateTimeOffset.UtcNow, hostCt))
            return Abandoned();

        var axeVersion = result.TestEngine?.Version ?? _a11yOptions.ExpectedAxeVersion;
        var normalizedUrl = UrlNormalizer.Normalize(run.Url) ?? run.Url;
        var mapped = AxeResultMapper.Map(result, run.WebsiteId, normalizedUrl, axeVersion, ruleSet, _a11yOptions);

        var sameRule = mapped.Drafts.Where(d => d.PlatformRuleCode == run.RuleCode).ToList();
        if (sameRule.Any(d => d.Fingerprint == run.Fingerprint))
            return new CheckResult(RunOutcome.Failed, VerificationReason.StillDetected, "The rule still finds this problem on the live page.",
                StillDetected: true);

        // The page no longer fails outright but axe can't decide: a person has to look, so this is not a pass.
        if (sameRule.Any(d => d.ReviewType == A11yReviewType.NeedsReview))
            return new CheckResult(RunOutcome.Inconclusive, VerificationReason.NowNeedsReview,
                "The rule no longer fails automatically, but now needs a manual check.", StillDetected: false);

        if (sameRule.Count > 0)
            return new CheckResult(RunOutcome.Failed, VerificationReason.StillDetected, "The rule still finds this problem on the live page.",
                StillDetected: true);

        return new CheckResult(RunOutcome.Passed, null, "The rule no longer finds this problem on the live page.", StillDetected: false);
    }

    private static CheckResult Abandoned() =>
        new(RunOutcome.Inconclusive, VerificationReason.RuleError, "The run was taken over by another worker.");

    private static string AfterSnapshot(VerificationRunRow run, CheckResult result) => JsonSerializer.Serialize(new
    {
        checkedAt = DateTimeOffset.UtcNow,
        ruleVersion = run.RuleVersion,
        strategy = run.Strategy,
        statusCode = result.StatusCode,
        stillDetected = result.StillDetected,
        cacheHint = result.CacheHint
    }, JsonOptions);
}
