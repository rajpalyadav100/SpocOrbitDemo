using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.OnPageReports;

namespace SpocOrbit.Platform.Application.Commands.CreateOnPageReport;

/// <summary>DG-ON-014 F1.5: queues an On-Page SEO report (Full or Custom) for background generation.</summary>
public class CreateOnPageReportRequest : OnPageReportConfigRequest, IRequest<ApiResponse<OnPageReportDto>>
{
    /// <summary>From the Idempotency-Key header; a repeat by the same user returns the existing report.</summary>
    public string? IdempotencyKey { get; set; }
}
