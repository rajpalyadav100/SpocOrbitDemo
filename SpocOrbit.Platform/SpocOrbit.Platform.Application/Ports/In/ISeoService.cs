using SpocOrbit.Platform.Application.Models.Seo;
using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Application.Ports.In;

/// <summary>Query SEO findings for the UI (tenant-scoped).</summary>
public interface ISeoService
{
    Task<SeoFindingsResponse> ListFindingsAsync(Guid organizationId, Guid websiteId,
        SeoCategory? category, SeoSeverity? severity, FindingStatus? status, CancellationToken ct = default);

    /// <summary>DG-ON-001-BE: read-only On-Page SEO overview for a website (404 if the website, or the optional crawl, isn't the caller's).</summary>
    Task<SeoOverviewDto> GetOverviewAsync(Guid organizationId, Guid websiteId, Guid? crawlJobId, CancellationToken ct = default);

    /// <summary>GAP-18: sets the unified issue status (Open, InReview, Accepted, Ignored, Fixed) of one finding and its lifecycle issue through
    /// <see cref="IIssueStatusService"/>. Resolved only follows a passed verification.
    /// If the same issue is detected again on a later crawl, it automatically re-opens.</summary>
    Task<SeoFindingDto> UpdateFindingStatusAsync(Guid organizationId, Guid userId, Guid websiteId, Guid findingId,
        string status, CancellationToken ct = default);

    /// <summary>Re-fetches the finding's live page and asks the AI copy assistant for a page-specific
    /// title/meta description suggestion (only meaningful for SEO_TITLE_* / SEO_META_DESC_* findings).</summary>
    Task<SeoCopySuggestionDto> GenerateCopySuggestionAsync(Guid organizationId, Guid websiteId, Guid findingId,
        CancellationToken ct = default);
}
