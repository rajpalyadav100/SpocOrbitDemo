using MediatR;
using SpocOrbit.Platform.Application.Models.Content;

namespace SpocOrbit.Platform.Application.Queries.ExportContentAnalysis;

/// <summary>DG-ON-006: streamed CSV of the filtered pages (<c>scope=pages</c>) or issues (<c>scope=issues</c>) of an audit snapshot. Carries the same
/// filters as the list requests. Not wrapped in ApiResponse because the response is a file; errors are thrown before streaming starts and still use the standard envelope.</summary>
public class ExportContentAnalysisRequest : IRequest<ContentExportDto>
{
    public Guid WebsiteId { get; set; }
    public Guid AuditId { get; set; }
    /// <summary>pages or issues.</summary>
    public string Scope { get; set; } = ContentExportScopes.Pages;
    public string? Search { get; set; }
    /// <summary>Page status (Analyzed...) for scope=pages; Open, Ignored or Resolved for scope=issues.</summary>
    public string? Status { get; set; }
    public string? PageType { get; set; }
    public string? IssueState { get; set; }
    public string? Severity { get; set; }
    public string? Category { get; set; }
    public string? RuleCode { get; set; }
}
