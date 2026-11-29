using MediatR;
using SpocOrbit.Platform.Application.Models.AuditHistory;

namespace SpocOrbit.Platform.Application.Queries.ExportAuditHistory;

/// <summary>Design gap 6: the audit history list as CSV, with the same filters and sort as the list.</summary>
public class ExportAuditHistoryRequest : IRequest<AuditHistoryExportDto>
{
    public Guid WebsiteId { get; set; }
    public string? Search { get; set; }
    public string? Status { get; set; }
    public string? Type { get; set; }
    public DateTimeOffset? From { get; set; }
    public DateTimeOffset? To { get; set; }
    public string? SortBy { get; set; }
    public string? SortDirection { get; set; }
}
