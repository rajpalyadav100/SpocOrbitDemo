using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.OnPageReports;

namespace SpocOrbit.Platform.Application.Queries.GetOnPageReportConfiguration;

/// <summary>DG-ON-014 F1.9: supported report sections, formats, severities and limits for the organization.</summary>
public class GetOnPageReportConfigurationRequest : IRequest<ApiResponse<OnPageReportConfigurationDto>>
{
}
