using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.OnPageReports;

namespace SpocOrbit.Platform.Application.Commands.ArchiveOnPageExport;

/// <summary>DG-ON-014 F2.9: removes the export file and archives the record according to policy.</summary>
public class ArchiveOnPageExportRequest : IRequest<ApiResponse<OnPageExportDto>>
{
    public Guid ExportId { get; set; }
}
