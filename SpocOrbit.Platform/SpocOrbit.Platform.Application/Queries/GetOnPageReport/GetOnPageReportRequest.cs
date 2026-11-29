using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.OnPageReports;

namespace SpocOrbit.Platform.Application.Queries.GetOnPageReport;

/// <summary>DG-ON-014 F1.6: report details.</summary>
public class GetOnPageReportRequest : IRequest<ApiResponse<OnPageReportDto>>
{
    public Guid ReportId { get; set; }
}
