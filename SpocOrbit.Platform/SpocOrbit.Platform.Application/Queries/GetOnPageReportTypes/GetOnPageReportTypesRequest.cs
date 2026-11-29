using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.OnPageReports;

namespace SpocOrbit.Platform.Application.Queries.GetOnPageReportTypes;

/// <summary>DG-ON-014 F1.1: On-Page SEO report types and the sections/formats each supports (empty when the plan has no reports).</summary>
public class GetOnPageReportTypesRequest : IRequest<ApiResponse<IReadOnlyList<OnPageReportTypeDto>>>
{
}
