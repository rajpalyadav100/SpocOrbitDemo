using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.OnPageReports;

namespace SpocOrbit.Platform.Application.Queries.GetOnPageExport;

/// <summary>DG-ON-014 F2.5: export details.</summary>
public class GetOnPageExportRequest : IRequest<ApiResponse<OnPageExportDto>>
{
    public Guid ExportId { get; set; }
}
