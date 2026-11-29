using MediatR;
using SpocOrbit.Platform.Application.Models.Sitemap;

namespace SpocOrbit.Platform.Application.Queries.ExportSitemaps;

/// <summary>GAP-06: streamed CSV of the audit's filtered sitemap issues (<c>scope=issues</c>) or of one sitemap file's filtered URLs (<c>scope=urls</c>,
/// with <see cref="SitemapId"/>). Carries the same filters as the list requests. Not wrapped in ApiResponse because the response is a file; errors are thrown
/// before streaming starts and still use the standard envelope.</summary>
public class ExportSitemapsRequest : IRequest<SitemapExportDto>
{
    public Guid WebsiteId { get; set; }
    public Guid CrawlJobId { get; set; }
    /// <summary>issues or urls.</summary>
    public string Scope { get; set; } = SitemapExportScopes.Issues;
    /// <summary>The sitemap file whose URLs are exported; required for <c>scope=urls</c>.</summary>
    public Guid? SitemapId { get; set; }
    public string? Search { get; set; }
    public string? Severity { get; set; }
    public string? RuleCode { get; set; }
    public string? Status { get; set; }
    public string? Indexability { get; set; }
    public string? CanonicalStatus { get; set; }
    public bool? FoundInCrawl { get; set; }
    public string? SortBy { get; set; }
    public string? SortDirection { get; set; }
}
