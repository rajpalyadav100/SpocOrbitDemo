using System.Text.Json;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Crawling;
using SpocOrbit.Platform.Application.Models.Problems;
using SpocOrbit.Platform.Application.Models.Verification;
using SpocOrbit.Platform.Application.Models.Websites;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Application.Verification;
using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Domain.Constants;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Domain.Exceptions;
using Microsoft.Extensions.Logging;

namespace SpocOrbit.Platform.Application.Services;

/// <summary>BE-FIX-002: requests and reads verification runs. It never fetches a page and never changes a finding —
/// the background runner does the re-check and <see cref="ProblemResolutionService"/> applies the result.</summary>
public sealed class VerificationService : IVerificationService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly IProblemRepository _problems;
    private readonly IWebsiteRepository _websites;
    private readonly IVerificationRunRepository _runs;
    private readonly IEntitlementService _entitlements;
    private readonly VerificationOptions _options;
    private readonly IClock _clock;
    private readonly ILogger<VerificationService> _logger;

    public VerificationService(IProblemRepository problems, IWebsiteRepository websites, IVerificationRunRepository runs,
        IEntitlementService entitlements, VerificationOptions options, IClock clock, ILogger<VerificationService> logger)
    {
        _problems = problems;
        _websites = websites;
        _runs = runs;
        _entitlements = entitlements;
        _options = options;
        _clock = clock;
        _logger = logger;
    }

    public async Task<VerificationRequestResultDto> RequestAsync(Guid organizationId, Guid userId, ProblemSource source,
        Guid findingId, string? idempotencyKey, CancellationToken ct = default)
    {
        var key = idempotencyKey?.Trim();
        if (string.IsNullOrEmpty(key))
            throw new PreconditionRequiredException($"{VerificationErrorCodes.KeyRequired}: send an Idempotency-Key header (max {VerificationLimits.MaxIdempotencyKeyLength} characters).");
        if (key.Length > VerificationLimits.MaxIdempotencyKeyLength)
            throw Invalid("Idempotency-Key", $"The Idempotency-Key header can be at most {VerificationLimits.MaxIdempotencyKeyLength} characters.");

        var finding = await _problems.GetDetailAsync(organizationId, source, findingId, ct)
            ?? throw new NotFoundException("Problem", findingId);

        var rule = VerificationRuleRegistry.Get(source, finding.RuleCode);
        if (!rule.IsSupported)
            throw Invalid(VerificationErrorCodes.NotSupported, rule.UnsupportedReason ?? "This problem can't be verified automatically.");

        if (source == ProblemSource.Accessibility
            && !await _entitlements.IsFeatureEnabledAsync(organizationId, FeatureCodes.AccessibilityScan, ct).ConfigureAwait(false))
            throw new EntitlementException(FeatureCodes.AccessibilityScan, null, 0,
                "Accessibility verification isn't included in your plan.");

        var website = await _websites.GetAsync(organizationId, finding.WebsiteId, ct)
            ?? throw new NotFoundException("Website", finding.WebsiteId);
        var pageProblem = PageNotAllowedReason(website, finding.Url);
        if (pageProblem is not null)
            throw Invalid(VerificationErrorCodes.PageNotAllowed, pageProblem);

        var existing = await _runs.GetByIdempotencyKeyAsync(organizationId, userId, key, ct);
        if (existing is not null)
            return ReplayOrReject(existing, source, findingId);

        var active = await _runs.GetActiveAsync(organizationId, finding.WebsiteId, finding.Fingerprint, ct);
        if (active is not null)
            return Result(active, alreadyRunning: true, replayed: false, rule.Strategy);

        await EnsureQuotaAsync(organizationId, finding.WebsiteId, ct);

        var now = _clock.UtcNow;
        var created = await _runs.TryCreateAsync(new NewVerificationRun(
            organizationId, finding.WebsiteId, source.ToString(), findingId, finding.Fingerprint, finding.RuleCode, rule.Strategy,
            rule.RuleVersion, finding.Url, userId, key, Math.Max(1, _options.MaxAttempts), BeforeSnapshot(finding),
            now.AddSeconds(Math.Max(30, _options.ExpirySeconds))), ct);

        if (created is null)
        {
            // Lost a race with a concurrent request: the other request's run (same key, or the active one) is the answer.
            var raced = await _runs.GetByIdempotencyKeyAsync(organizationId, userId, key, ct);
            if (raced is not null) return ReplayOrReject(raced, source, findingId);
            var other = await _runs.GetActiveAsync(organizationId, finding.WebsiteId, finding.Fingerprint, ct)
                ?? throw new ConflictException("A verification for this problem was just started. Try again.");
            return Result(other, alreadyRunning: true, replayed: false, rule.Strategy);
        }

        _logger.LogInformation("Verification {RunId} queued for {RuleCode} ({Strategy})", created.Id, created.RuleCode, created.Strategy);
        return Result(created, alreadyRunning: false, replayed: false, rule.Strategy);
    }

    public async Task<VerificationRunDto> GetRunAsync(Guid organizationId, Guid runId, CancellationToken ct = default)
    {
        var run = await _runs.GetByIdAsync(organizationId, runId, ct) ?? throw new NotFoundException("VerificationRun", runId);
        return VerificationMapper.ToDto(run);
    }

    public async Task<PagedResult<VerificationRunDto>> ListHistoryAsync(Guid organizationId, ProblemSource source, Guid findingId,
        PageRequest page, CancellationToken ct = default)
    {
        var finding = await _problems.GetDetailAsync(organizationId, source, findingId, ct)
            ?? throw new NotFoundException("Problem", findingId);

        var (items, total) = await _runs.ListForProblemAsync(organizationId, finding.WebsiteId, finding.Fingerprint, page, ct);
        return new PagedResult<VerificationRunDto>(items.Select(VerificationMapper.ToDto).ToList(), page.Page, page.PageSize, total);
    }

    public async Task<VerificationSupportDto> GetSupportAsync(Guid organizationId, ProblemSource source, Guid findingId,
        CancellationToken ct = default)
    {
        var finding = await _problems.GetDetailAsync(organizationId, source, findingId, ct)
            ?? throw new NotFoundException("Problem", findingId);
        var website = await _websites.GetAsync(organizationId, finding.WebsiteId, ct)
            ?? throw new NotFoundException("Website", finding.WebsiteId);

        var rule = VerificationRuleRegistry.Get(source, finding.RuleCode);
        var pageProblem = PageNotAllowedReason(website, finding.Url);
        var entitled = source != ProblemSource.Accessibility
                       || await _entitlements.IsFeatureEnabledAsync(organizationId, FeatureCodes.AccessibilityScan, ct);
        var active = await _runs.GetActiveAsync(organizationId, finding.WebsiteId, finding.Fingerprint, ct);

        return new VerificationSupportDto(rule.IsSupported, rule.Strategy, rule.RuleVersion, rule.UnsupportedReason,
            pageProblem is null, pageProblem, entitled, active?.Id);
    }

    // ---------------- helpers ----------------

    private static VerificationRequestResultDto ReplayOrReject(VerificationRunRow existing, ProblemSource source, Guid findingId)
    {
        if (existing.FindingId != findingId || !string.Equals(existing.Source, source.ToString(), StringComparison.Ordinal))
            throw Invalid(VerificationErrorCodes.KeyReused, "This Idempotency-Key was already used for a different problem. Use a new key.");
        return Result(existing, alreadyRunning: false, replayed: true, existing.Strategy);
    }

    private static VerificationRequestResultDto Result(VerificationRunRow run, bool alreadyRunning, bool replayed, string strategy)
    {
        VerificationMetrics.RecordRequested(strategy, alreadyRunning);
        return new VerificationRequestResultDto(VerificationMapper.ToDto(run), alreadyRunning, replayed, VerificationMapper.StatusUrl(run.Id));
    }

    private async Task EnsureQuotaAsync(Guid organizationId, Guid websiteId, CancellationToken ct)
    {
        var now = _clock.UtcNow;
        if (await _runs.CountRequestsAsync(organizationId, websiteId, now.AddHours(-1), ct) >= _options.MaxRequestsPerWebsitePerHour)
            throw new RateLimitedException("Too many verifications for this website in the last hour. Try again later.", 3600);
        if (await _runs.CountRequestsAsync(organizationId, null, now.AddDays(-1), ct) >= _options.MaxRequestsPerOrganizationPerDay)
            throw new RateLimitedException("Your organization reached today's verification limit. Try again tomorrow.", 86400);
    }

    /// <summary>The page must belong to the website, and an unverified website only gets its start URL re-checked
    /// (same restriction as the accessibility scanner).</summary>
    public static string? PageNotAllowedReason(WebsiteRow website, string pageUrl)
    {
        if (website.Status == (int)WebsiteStatus.Archived)
            return "This website is archived. Restore it to verify fixes.";

        if (!Uri.TryCreate(pageUrl, UriKind.Absolute, out var page) || !Uri.TryCreate(website.Url, UriKind.Absolute, out var root))
            return "This page's address isn't valid.";

        if (!SameSite(page.Host, root.Host))
            return "This page isn't on the website's domain.";

        var verified = website.VerificationStatus == (int)WebsiteVerificationStatus.Verified;
        if (!verified && UrlNormalizer.Normalize(pageUrl) != UrlNormalizer.Normalize(website.Url))
            return "Verify ownership of this website to re-check pages other than its start page.";

        return null;
    }

    public static bool SameSite(string a, string b) =>
        string.Equals(Strip(a), Strip(b), StringComparison.OrdinalIgnoreCase);

    private static string Strip(string host) => host.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? host[4..] : host;

    private static string BeforeSnapshot(ProblemDetailRow f)
    {
        var snapshot = new
        {
            workflowStatus = ((FindingStatus)f.Status).ToString(),
            changeStatus = f.ChangeStatus,
            reviewType = f.ReviewType,
            severity = f.Severity,
            firstSeenAt = f.FirstSeenAt,
            lastSeenAt = f.LastSeenAt,
            description = Truncate(f.Description, 500)
        };
        return JsonSerializer.Serialize(snapshot, JsonOptions);
    }

    private static string Truncate(string text, int max) => text.Length <= max ? text : text[..max];

    private static ValidationException Invalid(string code, string message) => new(new Dictionary<string, string[]>
    {
        ["code"] = new[] { code },
        ["message"] = new[] { message }
    });
}
