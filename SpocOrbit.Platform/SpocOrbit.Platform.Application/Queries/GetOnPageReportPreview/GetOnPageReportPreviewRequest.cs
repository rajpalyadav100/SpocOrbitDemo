using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.OnPageReports;

namespace SpocOrbit.Platform.Application.Queries.GetOnPageReportPreview;

/// <summary>DG-ON-014 F1.6: report data for the selected sections, pinned to the report's audit.</summary>
public class GetOnPageReportPreviewRequest : IRequest<ApiResponse<OnPageReportDataDto>>
{
    public Guid ReportId { get; set; }
}
