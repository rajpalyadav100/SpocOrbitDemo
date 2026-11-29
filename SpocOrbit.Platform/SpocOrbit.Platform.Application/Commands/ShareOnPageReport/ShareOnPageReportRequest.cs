using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.OnPageReports;

namespace SpocOrbit.Platform.Application.Commands.ShareOnPageReport;

/// <summary>DG-ON-014: emails a link to a completed report to teammates (members of the caller's organization only; there is no public link).</summary>
public class ShareOnPageReportRequest : IRequest<ApiResponse<OnPageReportShareResultDto>>
{
    public Guid ReportId { get; set; }
    public List<string> Recipients { get; set; } = new();
    public string? Message { get; set; }
}
