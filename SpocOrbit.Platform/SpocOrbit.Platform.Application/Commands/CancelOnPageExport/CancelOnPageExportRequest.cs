using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.OnPageReports;

namespace SpocOrbit.Platform.Application.Commands.CancelOnPageExport;

/// <summary>DG-ON-014 F2.4: cancels a queued or running export.</summary>
public class CancelOnPageExportRequest : IRequest<ApiResponse<OnPageExportDto>>
{
    public Guid ExportId { get; set; }
}
