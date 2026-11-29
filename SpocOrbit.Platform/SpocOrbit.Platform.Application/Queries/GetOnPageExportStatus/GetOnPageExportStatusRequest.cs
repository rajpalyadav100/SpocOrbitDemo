using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.OnPageReports;

namespace SpocOrbit.Platform.Application.Queries.GetOnPageExportStatus;

/// <summary>DG-ON-014 F2.5: export progress, timestamps and transition history.</summary>
public class GetOnPageExportStatusRequest : IRequest<ApiResponse<OnPageExportStatusDto>>
{
    public Guid ExportId { get; set; }
}
