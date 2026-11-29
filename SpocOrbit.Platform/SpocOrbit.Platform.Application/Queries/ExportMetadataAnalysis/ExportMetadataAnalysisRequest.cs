using MediatR;
using SpocOrbit.Platform.Application.Models.Metadata;

namespace SpocOrbit.Platform.Application.Queries.ExportMetadataAnalysis;

/// <summary>DG-ON-005: streamed CSV of the filtered pages (<c>scope=pages</c>) or issues (<c>scope=issues</c>) of an audit snapshot. Carries the same
/// filters as the list requests. Not wrapped in ApiResponse because the response is a file; errors are thrown before streaming starts and still use the standard envelope.</summary>
public class ExportMetadataAnalysisRequest : IRequest<MetadataExportDto>
{
    public Guid WebsiteId { get; set; }
    public Guid AuditId { get; set; }
    /// <summary>pages or issues.</summary>
    public string Scope { get; set; } = MetadataExportScopes.Pages;
    public string? Search { get; set; }
    public string? Status { get; set; }
    public string? Indexability { get; set; }
    public string? IssueCategory { get; set; }
    public string? ContentType { get; set; }
    public string? Severity { get; set; }
    public string? Category { get; set; }
    public string? IssueType { get; set; }
    public string? RuleCode { get; set; }
}
