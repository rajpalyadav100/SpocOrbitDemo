using MediatR;
using SpocOrbit.Platform.Application.Models.StructuredData;

namespace SpocOrbit.Platform.Application.Queries.ExportStructuredData;

/// <summary>GAP-07: streamed CSV of the filtered Structured Data issues or schema entities of an audit. Carries the same filters as the list requests. Not wrapped in
/// ApiResponse because the response is a file; errors are thrown before streaming starts and still use the standard envelope.</summary>
public class ExportStructuredDataRequest : IRequest<StructuredDataExportDto>
{
    public Guid WebsiteId { get; set; }
    /// <summary>The audit (crawl job) id.</summary>
    public Guid AuditId { get; set; }
    /// <summary>issues or entities.</summary>
    public string Scope { get; set; } = StructuredDataExportScopes.Issues;
    public string? Search { get; set; }
    public string? SchemaType { get; set; }
    /// <summary>Issues only.</summary>
    public string? RuleCode { get; set; }
    /// <summary>Issues only.</summary>
    public string? Severity { get; set; }
    /// <summary>Issues only: Open, Ignored or Resolved.</summary>
    public string? Status { get; set; }
    /// <summary>Issues only.</summary>
    public string? PageUrl { get; set; }
    /// <summary>Entities only: JsonLd or Microdata.</summary>
    public string? Format { get; set; }
    /// <summary>Entities only.</summary>
    public string? ParsingStatus { get; set; }
    /// <summary>Entities only.</summary>
    public string? ValidationStatus { get; set; }
    public string? SortBy { get; set; }
    public string? SortDirection { get; set; }
}
