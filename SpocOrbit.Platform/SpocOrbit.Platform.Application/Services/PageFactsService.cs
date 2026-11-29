using System.Text.Json;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.Crawl;
using SpocOrbit.Platform.Application.Models.PageFacts;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Domain.Exceptions;

namespace SpocOrbit.Platform.Application.Services;

/// <summary>
/// DG-ON-003: tenant-scoped page-facts reads and the extraction start command. Every call first proves the website belongs to the
/// organization and the audit (crawl job) belongs to that website - otherwise 404 - and only then reads persisted rows;
/// nothing is hardcoded and raw HTML is never returned.
/// </summary>
public sealed class PageFactsService : IPageFactsService
{
    private readonly IPageFactsRepository _facts;
    private readonly ICrawlRunRepository _runs;
    private readonly IWebsiteRepository _websites;
    private readonly IClock _clock;

    public PageFactsService(IPageFactsRepository facts, ICrawlRunRepository runs, IWebsiteRepository websites, IClock clock)
    {
        _facts = facts;
        _runs = runs;
        _websites = websites;
        _clock = clock;
    }

    public async Task<StartExtractionResponse> StartExtractionAsync(Guid organizationId, Guid websiteId, Guid auditId, bool retryFailedOnly,
        CancellationToken ct = default)
    {
        var job = await EnsureAuditAsync(organizationId, websiteId, auditId, ct);
        if ((CrawlJobStatus)job.Status != CrawlJobStatus.Completed)
        {
            throw new ConflictException("Extraction can only be started for a completed audit.");
        }

        // No duplicate active submissions: Pending rows mean a previous request is still being worked off.
        if (await _facts.CountPendingAsync(organizationId, websiteId, auditId, ct) > 0)
        {
            throw new ConflictException("An extraction for this audit is already in progress.");
        }

        var (total, eligible) = await _facts.EnqueueAsync(organizationId, websiteId, auditId, retryFailedOnly, _clock.UtcNow, ct);
        return eligible == 0
            ? new StartExtractionResponse(auditId, "NothingToExtract", total, 0, "No pages are eligible for extraction.")
            : new StartExtractionResponse(auditId, "Queued", total, eligible, "HTML extraction has been queued.");
    }

    public async Task<ExtractionSummaryDto> GetSummaryAsync(Guid organizationId, Guid websiteId, Guid auditId, CancellationToken ct = default)
    {
        await EnsureAuditAsync(organizationId, websiteId, auditId, ct);
        var c = await _facts.GetCountsAsync(organizationId, websiteId, auditId, ct);

        var extracted = Math.Max(0, c.Completed - c.Partial);
        var status = c.Pending > 0 ? "InProgress" : c.Completed + c.Failed + c.Skipped > 0 ? "Completed" : "NotStarted";
        var coverage = c.TotalPages == 0 ? 0 : Math.Round(100.0 * c.Completed / c.TotalPages, 1);
        return new ExtractionSummaryDto(auditId, status, c.TotalPages, extracted, c.Partial, c.Failed, c.Pending, c.Skipped,
            c.Completed, c.TotalImages, c.TotalLinks, c.StructuredDataPages, coverage);
    }

    public async Task<PageFactsOverviewDto> GetOverviewAsync(Guid organizationId, Guid websiteId, Guid auditId, CancellationToken ct = default)
    {
        await EnsureAuditAsync(organizationId, websiteId, auditId, ct);
        var (o, langs) = await _facts.GetOverviewAsync(organizationId, websiteId, auditId, ct);

        CountPercentDto P(int n) => new(n, o.Completed == 0 ? 0 : Math.Round(100.0 * n / o.Completed, 1));
        var languages = langs.OrderByDescending(l => l.PageCount).ThenBy(l => l.Language, StringComparer.Ordinal)
            .ToDictionary(l => string.IsNullOrWhiteSpace(l.Language) ? "unspecified" : l.Language!.ToLowerInvariant(), l => l.PageCount);
        return new PageFactsOverviewDto(P(o.Titles), P(o.MetaDescriptions), P(o.CanonicalUrls), P(o.Robots), P(o.Headings), languages,
            P(o.Viewports), P(o.StructuredData), P(o.OpenGraph), P(o.Hreflang));
    }

    public async Task<PagedResult<PageFactListItemDto>> ListAsync(Guid organizationId, Guid websiteId, Guid auditId, string? search,
        string? status, string? type, string? issues, string? sortBy, bool descending, int page, int pageSize, CancellationToken ct = default)
    {
        await EnsureAuditAsync(organizationId, websiteId, auditId, ct);
        var req = new PageRequest { Page = page, PageSize = pageSize };
        var filter = new PageFactListFilter(string.IsNullOrWhiteSpace(search) ? null : search.Trim(), ParseStatus(status),
            IsAll(type) ? null : type, IsAll(issues) ? null : issues, sortBy, descending);

        var (rows, total) = await _facts.ListAsync(organizationId, websiteId, auditId, filter, req, ct);
        var items = rows.Select(r => new PageFactListItemDto(r.CrawlPageId, r.Url, r.Title, r.MetaDescription, r.H1Count, r.WordCount,
            r.ImageCount, r.InternalLinks, r.ExternalLinks, ((ExtractionStatus)r.ExtractionStatus).ToString())).ToList();
        return new PagedResult<PageFactListItemDto>(items, req.Page, req.PageSize, total);
    }

    public async Task<PageFactDetailDto> GetAsync(Guid organizationId, Guid websiteId, Guid auditId, Guid crawlPageId, CancellationToken ct = default)
    {
        await EnsureAuditAsync(organizationId, websiteId, auditId, ct);

        // A page of another audit/tenant, or one without facts, is indistinguishable from a missing one (404).
        var r = await _facts.GetAsync(organizationId, websiteId, auditId, crawlPageId, ct)
                ?? throw new NotFoundException("Page facts", crawlPageId);

        return new PageFactDetailDto(r.CrawlPageId, r.CrawlJobId, r.Url, r.FinalUrl, r.StatusCode, r.ContentType,
            ((ExtractionStatus)r.ExtractionStatus).ToString(), r.ExtractionVersion, r.ContentHash, r.PageTitle, r.MetaDescription,
            r.CanonicalUrl, r.RobotsMeta, r.XRobotsTag, r.Language, r.Viewport, r.WordCount,
            ToJson(r.HeadingsJson), ToJson(r.ImagesJson), ToJson(r.LinksJson), ToJson(r.StructuredDataJson), ToJson(r.OpenGraphJson),
            ToJson(r.SocialMetadataJson), ToJson(r.HreflangJson), ToJson(r.ResponseHeadersJson),
            r.ExtractionErrorCode, r.ExtractionErrorMessage, r.ExtractedAt);
    }

    public async Task<PagedResult<PageFactElementDto>> ListElementsAsync(Guid organizationId, Guid websiteId, Guid auditId, string type,
        string? search, int page, int pageSize, CancellationToken ct = default)
    {
        var canonical = PageFactElementTypes.All.FirstOrDefault(t => t.Equals(type, StringComparison.OrdinalIgnoreCase))
                        ?? throw Invalid("type", $"Unsupported element type '{type}'.");
        await EnsureAuditAsync(organizationId, websiteId, auditId, ct);

        var req = new PageRequest { Page = page, PageSize = pageSize };
        var (rows, total) = await _facts.ListElementsAsync(organizationId, websiteId, auditId, canonical,
            string.IsNullOrWhiteSpace(search) ? null : search.Trim(), req, ct);
        var items = rows.Select(r => new PageFactElementDto(r.CrawlPageId, r.PageUrl, canonical, r.Name, r.Value, r.Detail)).ToList();
        return new PagedResult<PageFactElementDto>(items, req.Page, req.PageSize, total);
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

    private static int? ParseStatus(string? status) =>
        IsAll(status) ? null
        : Enum.TryParse<ExtractionStatus>(status, true, out var s) ? (int)s
        : throw Invalid("status", $"Unsupported status '{status}'.");

    private static ValidationException Invalid(string field, string message) =>
        new(new Dictionary<string, string[]> { [field] = new[] { message } });

    private static JsonElement? ToJson(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try { return JsonDocument.Parse(json).RootElement.Clone(); }
        catch (JsonException) { return null; }
    }
}
