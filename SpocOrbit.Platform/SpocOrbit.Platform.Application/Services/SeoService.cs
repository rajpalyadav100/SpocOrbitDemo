using SpocOrbit.Platform.Application.Models.AuditHistory;
using SpocOrbit.Platform.Application.Models.Seo;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Application.Seo;
using SpocOrbit.Platform.Domain.Constants;
using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Application.Services;

public sealed class SeoService : ISeoService
{
    private readonly ISeoFindingRepository _findings;
    private readonly IWebsiteRepository _websites;
    private readonly ICrawlJobRepository _jobs;
    private readonly IPageFetcherResolver _fetchers;
    private readonly ISeoCopyAssistant _copyAssistant;
    private readonly Configuration.SeoAiOptions _aiOptions;
    private readonly IEntitlementService _entitlements;
    private readonly IIssueStatusService _issueStatus;

    private const int OverviewTake = 5;
    /// <summary>GAP-03: AI credits charged per copy suggestion (the standard generation cost in <c>AiCreditCosts</c>).</summary>
    private const int CopySuggestionCredits = 10;

    public SeoService(ISeoFindingRepository findings, IWebsiteRepository websites, ICrawlJobRepository jobs,
        IPageFetcherResolver fetchers, ISeoCopyAssistant copyAssistant, Configuration.SeoAiOptions aiOptions, IEntitlementService entitlements,
        IIssueStatusService issueStatus)
    {
        _issueStatus = issueStatus;
        _entitlements = entitlements;
        _findings = findings;
        _websites = websites;
        _jobs = jobs;
        _fetchers = fetchers;
        _copyAssistant = copyAssistant;
        _aiOptions = aiOptions;
    }

    public async Task<SeoFindingsResponse> ListFindingsAsync(Guid organizationId, Guid websiteId,
        SeoCategory? category, SeoSeverity? severity, FindingStatus? status, CancellationToken ct = default)
    {
        // Tenant scope: the website must belong to the caller's organization.
        _ = await _websites.GetAsync(organizationId, websiteId, ct)
            ?? throw new Domain.Exceptions.NotFoundException("Website", websiteId);

        var rows = await _findings.ListAsync(organizationId, websiteId, category, severity, status, ct);
        var dtos = rows.Select(r => new SeoFindingDto(
            r.Id, r.RuleCode, ((SeoCategory)r.Category).ToString(), ((SeoSeverity)r.Severity).ToString(),
            r.Url, r.Evidence, r.Description, ((FindingStatus)r.Status).ToString(),
            r.FirstSeenAt, r.LastSeenAt)).ToList();

        var summary = new SeoFindingSummary(
            dtos.Count,
            dtos.Count(d => d.Severity == nameof(SeoSeverity.Error)),
            dtos.Count(d => d.Severity == nameof(SeoSeverity.Warning)),
            dtos.Count(d => d.Severity == nameof(SeoSeverity.Info)));

        return new SeoFindingsResponse(summary, dtos);
    }

    /// <summary>DG-ON-001-BE: builds the overview from current findings; see <see cref="SeoOverviewDto"/> for the crawl/summary rules.</summary>
    public async Task<SeoOverviewDto> GetOverviewAsync(Guid organizationId, Guid websiteId, Guid? crawlJobId, CancellationToken ct = default)
    {
        // Tenant scope: the website must belong to the caller's organization.
        var website = await _websites.GetAsync(organizationId, websiteId, ct)
            ?? throw new Domain.Exceptions.NotFoundException("Website", websiteId);

        var websiteDto = new SeoOverviewWebsiteDto(website.Id, website.Name, website.Url,
            ((WebsiteVerificationStatus)website.VerificationStatus).ToString());

        Models.Crawl.CrawlJobRow? crawl;
        if (crawlJobId is { } requestedId)
        {
            // The job must belong to the same organization AND website; anything else is a 404 (no existence leak).
            crawl = await _jobs.GetAsync(organizationId, requestedId, ct);
            if (crawl is null || crawl.WebsiteId != websiteId)
                throw new Domain.Exceptions.NotFoundException("CrawlJob", requestedId);
        }
        else
        {
            crawl = await _jobs.GetLatestCompletedByWebsiteAsync(organizationId, websiteId, ct)
                ?? await _jobs.GetLatestByWebsiteAsync(organizationId, websiteId, ct);
        }

        var crawlDto = crawl is null ? null : new Models.Crawl.CrawlJobDto(
            crawl.Id, crawl.WebsiteId, ((CrawlJobStatus)crawl.Status).ToString(), crawl.RequestedAt,
            crawl.StartedAt, crawl.CompletedAt, crawl.PagesCrawled, crawl.Error);

        // No crawl, or one that hasn't completed: never present zero issues as if a crawl had finished.
        if (crawl is null || crawl.Status != (int)CrawlJobStatus.Completed)
            return new SeoOverviewDto(websiteDto, crawlDto, null, Array.Empty<SeoTopIssueDto>(),
                Array.Empty<SeoTopPageDto>(), Array.Empty<SeoFindingDto>());

        var counts = await _findings.GetCurrentSeverityCountsAsync(organizationId, websiteId, ct);
        var topRules = await _findings.GetTopRulesAsync(organizationId, websiteId, OverviewTake, ct);
        var topPages = await _findings.GetTopPagesAsync(organizationId, websiteId, OverviewTake, ct);
        var recent = await _findings.ListRecentCurrentAsync(organizationId, websiteId, OverviewTake, ct);

        int Count(SeoSeverity s) => counts.Where(c => c.Severity == (int)s).Sum(c => c.FindingCount);
        int errors = Count(SeoSeverity.Error), warnings = Count(SeoSeverity.Warning), info = Count(SeoSeverity.Info);
        var summary = new SeoOverviewSummaryDto(crawl.PagesCrawled, errors, warnings, info, errors + warnings + info);

        var topIssues = topRules.Select(r => new SeoTopIssueDto(
            r.RuleCode, ((SeoCategory)r.Category).ToString(), ((SeoSeverity)r.Severity).ToString(), r.PagesAffected,
            crawl.PagesCrawled > 0 ? Math.Round(r.PagesAffected * 100.0 / crawl.PagesCrawled, 1) : null)).ToList();

        return new SeoOverviewDto(websiteDto, crawlDto, summary, topIssues,
            topPages.Select(p => new SeoTopPageDto(p.Url, p.IssueCount)).ToList(),
            recent.Select(r => new SeoFindingDto(
                r.Id, r.RuleCode, ((SeoCategory)r.Category).ToString(), ((SeoSeverity)r.Severity).ToString(),
                r.Url, r.Evidence, r.Description, ((FindingStatus)r.Status).ToString(),
                r.FirstSeenAt, r.LastSeenAt)).ToList());
    }

    public async Task<SeoFindingDto> UpdateFindingStatusAsync(Guid organizationId, Guid userId, Guid websiteId, Guid findingId,
        string status, CancellationToken ct = default)
    {
        // DG-FIX-002 / BE-FIX-002: Resolved only comes from a passed verification (the handler also audits the attempt).
        if (string.Equals(status, IssueStatuses.Resolved, StringComparison.OrdinalIgnoreCase))
            throw new Domain.Exceptions.VerificationRequiredException(
                $"{Domain.Exceptions.VerificationRequiredException.ErrorCode}: a problem can only become Resolved after a passed verification.",
                $"/api/v1/problems/Seo/{findingId}/verifications");

        // GAP-18: the unified issue status set.
        var name = IssueStatuses.Normalize(status)
            ?? throw new Domain.Exceptions.ValidationException(new Dictionary<string, string[]> { ["status"] = new[] { IssueStatuses.SettableMessage } });

        // Tenant scope: the website must belong to the caller's organization.
        _ = await _websites.GetAsync(organizationId, websiteId, ct)
            ?? throw new Domain.Exceptions.NotFoundException("Website", websiteId);

        // The finding row is updated first through its own statement, which also reopens a Resolved finding and drops its resolution link;
        // the unified workflow then records the status on the lifecycle issue (its finding mirror is a no-op by then).
        var row = await _findings.UpdateStatusAsync(organizationId, websiteId, findingId,
                      name == IssueStatuses.Ignored ? FindingStatus.Ignored : FindingStatus.Open, ct)
                  ?? throw new Domain.Exceptions.NotFoundException("SeoFinding", findingId);
        await _issueStatus.SetIssueStatusAsync(organizationId, userId, websiteId, IssueStatusTarget.ForFinding(findingId), name, ct);

        return new SeoFindingDto(
            row.Id, row.RuleCode, ((SeoCategory)row.Category).ToString(), ((SeoSeverity)row.Severity).ToString(),
            row.Url, row.Evidence, row.Description, name,
            row.FirstSeenAt, row.LastSeenAt);
    }

    public async Task<SeoCopySuggestionDto> GenerateCopySuggestionAsync(Guid organizationId, Guid websiteId, Guid findingId,
        CancellationToken ct = default)
    {
        // PLAN-FREE-001: the copy assistant calls a paid AI provider, so it needs the plan's AI feature like every other AI path (402).
        if (!await _entitlements.IsFeatureEnabledAsync(organizationId, FeatureCodes.OnPageAiCredits, ct))
            throw new Domain.Exceptions.EntitlementException(FeatureCodes.OnPageAiCredits, null, 0,
                "AI copy suggestions are not included in your plan. Upgrade to a paid plan to use them.");

        // GAP-03: copy suggestions draw on the monthly AI credit quota; blocked at the limit before any page fetch or provider call.
        await _entitlements.EnsureWithinLimitAsync(organizationId, FeatureCodes.OnPageAiCredits, CopySuggestionCredits, ct);

        // DG-AI-001: configured when any AI provider is enabled (AiProviders or the legacy SeoAi section).
        if (!_copyAssistant.IsConfigured)
            throw new Domain.Exceptions.ExternalServiceException(
                "The AI copy assistant isn't configured yet. Enable a provider under AiProviders (or SeoAi).");

        // Tenant scope: the website must belong to the caller's organization.
        var website = await _websites.GetAsync(organizationId, websiteId, ct)
            ?? throw new Domain.Exceptions.NotFoundException("Website", websiteId);

        var finding = await _findings.GetByIdAsync(organizationId, websiteId, findingId, ct)
            ?? throw new Domain.Exceptions.NotFoundException("SeoFinding", findingId);

        // Re-fetch the live page so the suggestion is grounded in what's actually there today —
        // findings only persist the rule result, not the page HTML.
        var fetcher = _fetchers.Resolve((WebsiteRenderMode)website.RenderMode);
        var page = await fetcher.FetchAsync(finding.Url, ct);

        string? currentTitle = null, currentMetaDesc = null, h1 = null, excerpt = null;
        IReadOnlyList<string>? imagesMissingAlt = null;
        if (page.Html is not null)
        {
            currentTitle = SeoHtml.Title(page.Html);
            currentMetaDesc = SeoHtml.MetaContent(page.Html, "description");
            h1 = SeoHtml.FirstH1(page.Html);
            excerpt = SeoHtml.VisibleText(page.Html, _aiOptions.MaxContentChars);
            // IMG-001 / TECH-010 are the current-catalogue codes for the legacy SEO_IMG_ALT_* rule.
            if (finding.RuleCode.StartsWith("SEO_IMG_ALT", StringComparison.Ordinal)
                || finding.RuleCode is "IMG-001" or "TECH-010")
                imagesMissingAlt = SeoHtml.ImagesMissingAltSrcs(page.Html, finding.Url);
        }

        // Every SEO rule gets a suggestion: the issue text and evidence tell the assistant what is wrong on this page.
        var request = new SeoCopySuggestionRequest(finding.RuleCode, finding.Url, currentTitle, currentMetaDesc, h1, excerpt, imagesMissingAlt,
            finding.Description, finding.Evidence);
        var suggestion = await _copyAssistant.SuggestAsync(request, ct)
            ?? throw new Domain.Exceptions.ExternalServiceException(
                "Couldn't get a suggestion from the AI copy assistant right now — please try again.");

        // GAP-03: charge only after the provider returned a suggestion (a failed call costs nothing).
        await _entitlements.RecordUsageAsync(organizationId, FeatureCodes.OnPageAiCredits, CopySuggestionCredits, null, "AI copy suggestion", ct);
        return suggestion;
    }
}
