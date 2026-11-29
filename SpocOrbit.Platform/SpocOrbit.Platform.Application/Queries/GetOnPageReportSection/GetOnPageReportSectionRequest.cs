using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.OnPageReports;

namespace SpocOrbit.Platform.Application.Queries.GetOnPageReportSection;

/// <summary>DG-ON-014 F1.6: one section of the report (for example technicalIssues).</summary>
public class GetOnPageReportSectionRequest : IRequest<ApiResponse<OnPageReportSectionDto>>
{
    public Guid ReportId { get; set; }
    public string SectionKey { get; set; } = string.Empty;
}
