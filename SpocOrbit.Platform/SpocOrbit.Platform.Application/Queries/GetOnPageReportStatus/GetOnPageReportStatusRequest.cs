using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.OnPageReports;

namespace SpocOrbit.Platform.Application.Queries.GetOnPageReportStatus;

/// <summary>DG-ON-014 F1.7: generation status, progress and transition history.</summary>
public class GetOnPageReportStatusRequest : IRequest<ApiResponse<OnPageReportStatusDto>>
{
    public Guid ReportId { get; set; }
}
