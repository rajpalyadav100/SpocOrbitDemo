using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.OnPageReports;

namespace SpocOrbit.Platform.Application.Commands.ValidateOnPageReport;

/// <summary>DG-ON-014 F1.2: validates a report configuration (website, audit run, sections, format, entitlement) without creating anything.</summary>
public class ValidateOnPageReportRequest : OnPageReportConfigRequest, IRequest<ApiResponse<OnPageReportValidationDto>>
{
}
