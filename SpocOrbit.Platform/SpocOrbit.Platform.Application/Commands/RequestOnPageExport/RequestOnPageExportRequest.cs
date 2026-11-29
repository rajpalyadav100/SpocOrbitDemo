using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.OnPageReports;

namespace SpocOrbit.Platform.Application.Commands.RequestOnPageExport;

/// <summary>DG-ON-014 F2.3: queues a PDF/CSV export of an On-Page report for background generation.</summary>
public class RequestOnPageExportRequest : IRequest<ApiResponse<OnPageExportDto>>
{
    public Guid ReportId { get; set; }
    /// <summary>Pdf (executive summary) or Csv.</summary>
    public string Format { get; set; } = string.Empty;
    /// <summary>CSV only: technicalIssues, metadata, content, links, sitemap, performance or pageData.</summary>
    public string? Dataset { get; set; }
    public List<string>? Sections { get; set; }
    /// <summary>From the Idempotency-Key header; a repeat by the same user returns the existing export.</summary>
    public string? IdempotencyKey { get; set; }
}
