using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.OnPageReports;

namespace SpocOrbit.Platform.Application.Commands.CancelOnPageReport;

/// <summary>DG-ON-014: cancels a queued or running report (the plan usage recorded at creation is reversed).</summary>
public class CancelOnPageReportRequest : IRequest<ApiResponse<OnPageReportDto>>
{
    public Guid ReportId { get; set; }
}
