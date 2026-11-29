using MediatR;
using SpocOrbit.Platform.Application.Models.Technical;

namespace SpocOrbit.Platform.Application.Queries.ExportTechnicalSeo;

/// <summary>GAP-05: streamed CSV of the filtered Technical SEO findings or one analysis tab (indexability, canonicals, redirects) of an audit.
/// Carries the same filters as the list requests. Not wrapped in ApiResponse because the response is a file; errors are thrown before streaming
/// starts and still use the standard envelope.</summary>
public class ExportTechnicalSeoRequest : IRequest<TechnicalExportDto>
{
    public Guid WebsiteId { get; set; }
    /// <summary>The audit (crawl job) id.</summary>
    public Guid CrawlJobId { get; set; }
    /// <summary>findings, indexability, canonicals or redirects.</summary>
    public string Scope { get; set; } = TechnicalExportScopes.Findings;
    public string? Search { get; set; }
    public string? Severity { get; set; }
    public string? Category { get; set; }
    /// <summary>Open/Resolved/Ignored for findings; the tab's own status value for the analysis scopes.</summary>
    public string? Status { get; set; }
    public string? RuleCode { get; set; }
    public string? SortBy { get; set; }
    public string? SortDirection { get; set; }
}
